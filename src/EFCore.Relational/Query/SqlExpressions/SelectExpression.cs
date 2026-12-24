// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Query.Internal;

namespace Microsoft.EntityFrameworkCore.Query.SqlExpressions;

/// <summary>
///     <para>
///         An expression that represents a SELECT in a SQL tree.
///     </para>
///     <para>
///         This type is typically used by database providers (and other extensions). It is generally
///         not used in application code.
///     </para>
/// </summary>
/// <remarks>
///     This class is not publicly constructable. If this is a problem for your application or provider, then please file
///     an issue at <see href="https://github.com/dotnet/efcore">github.com/dotnet/efcore</see>.
/// </remarks>
// Class is sealed because there are no public/protected constructors. Can be unsealed if this is changed.
[DebuggerDisplay("{PrintShortSql(), nq}")]
public sealed partial class SelectExpression : TableExpressionBase
{
    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public const string DiscriminatorColumnAlias = "Discriminator";
    private static readonly IdentifierComparer IdentifierComparerInstance = new();

    private readonly List<ProjectionExpression> _projection = [];
    private readonly List<TableExpressionBase> _tables = [];
    private readonly List<SqlExpression> _groupBy = [];
    private readonly List<OrderingExpression> _orderings = [];

    private readonly List<(ColumnExpression Column, ValueComparer Comparer)> _identifier = [];
    private readonly List<(ColumnExpression Column, ValueComparer Comparer)> _childIdentifiers = [];

    private readonly SqlAliasManager _sqlAliasManager;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public bool IsMutable { get; private set; } = true;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public bool HasClientProjections
        => _clientProjections.Count > 0;
    private Dictionary<ProjectionMember, Expression> _projectionMapping = [];
    private List<Expression> _clientProjections = [];
    private readonly List<string?> _aliasForClientProjections = [];
    private CloningExpressionVisitor? _cloningExpressionVisitor;

    // #30915: when the nullable side of an outer join (the inner side, or for RIGHT/FULL joins the outer side) projects a
    // non-entity structure (anonymous type / DTO / GroupBy-with-aggregate), the shaper would otherwise construct that object
    // even on a no-match (all-NULL) row, throwing "Nullable object must have a value". Entities are protected via their
    // key-column null checks; non-entities have no such signal. AddJoin injects a marker column (NULL on no-match) into the
    // nullable side's subquery and records here the association (nullable-side shaper NewExpression/MemberInitExpression node
    // -> its marker ProjectionBindingExpression). A later phase (the projection binder) consults this side-table when
    // projecting the *whole* nullable-side object to gate it to null on no-match.
    // The shaper is intentionally left a bare New/MemberInit (NOT wrapped), so existing member-folds keep working.
    //
    // This is transient build-time state, consumed within the same join-building -> projection-binding window on this same
    // instance (the binder receives the identical New/MemberInit node and this SelectExpression instance). It is keyed on shaper
    // nodes that live on the ShapedQueryExpression (outside the SQL graph the cloning visitor traverses) and its values are
    // ProjectionBindingExpressions bound to "this"; neither would survive a meaningful remap through Clone. So, like
    // _aliasForClientProjections, it is deliberately NOT carried through Clone() - a clone simply starts with no markers (the
    // worst case being the later gate not firing, never an incorrect binding).
    private Dictionary<Expression, Expression>? _nonEntityNullabilityMarkers;

    // We need to remember identifiers before GroupBy in case it is final GroupBy and element selector has a collection
    // This state doesn't need to propagate
    // It should be only at top-level otherwise GroupBy won't be final operator.
    // Cloning skips it altogether (we don't clone top level with GroupBy)
    // Pushdown should null it out as if GroupBy was present was pushed down.
    private List<(ColumnExpression Column, ValueComparer Comparer)>? _preGroupByIdentifier;

    // A value computed by the database which identifies each row's group for a final GroupBy, used in place of the grouping terms when
    // the groupings are assembled on the client. Comparing the grouping terms on the client uses CLR equality, which can disagree with
    // the database's (a case-insensitive collation, trailing spaces); the database's own value can't. Same lifetime as
    // _preGroupByIdentifier: not cloned, and dropped by a pushdown.
    private SqlExpression? _groupIdentifier;

    private static ConstructorInfo? _quotingConstructor;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public SelectExpression(
        string? alias,
        List<TableExpressionBase> tables,
        SqlExpression? predicate,
        List<SqlExpression> groupBy,
        SqlExpression? having,
        List<ProjectionExpression> projections,
        bool distinct,
        List<OrderingExpression> orderings,
        SqlExpression? offset,
        SqlExpression? limit,
        ISet<string> tags,
        IReadOnlyDictionary<string, IAnnotation>? annotations,
        SqlAliasManager sqlAliasManager,
        bool isMutable)
        : base(alias, annotations)
    {
        Check.DebugAssert(!(isMutable && sqlAliasManager is null), "Need SqlAliasManager when the SelectExpression is mutable");

        _tables = tables;
        Predicate = predicate;
        _groupBy = groupBy;
        Having = having;
        _projection = projections;
        IsDistinct = distinct;
        _orderings = orderings;
        Offset = offset;
        Limit = limit;
        Tags = tags;
        IsMutable = isMutable;

        _sqlAliasManager = sqlAliasManager;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public SelectExpression(
        string? alias,
        IReadOnlyList<TableExpressionBase> tables,
        SqlExpression? predicate,
        IReadOnlyList<SqlExpression> groupBy,
        SqlExpression? having,
        IReadOnlyList<ProjectionExpression> projections,
        bool distinct,
        IReadOnlyList<OrderingExpression> orderings,
        SqlExpression? offset,
        SqlExpression? limit,
        SqlAliasManager sqlAliasManager,
        IReadOnlySet<string>? tags = null,
        IReadOnlyDictionary<string, IAnnotation>? annotations = null)
        : this(
            alias, tables.ToList(), predicate, groupBy.ToList(), having, projections.ToList(), distinct, orderings.ToList(),
            offset, limit, tags?.ToHashSet() ?? [], annotations, sqlAliasManager, isMutable: false)
    {
    }

    private SelectExpression(
        string? alias,
        List<TableExpressionBase> tables,
        List<SqlExpression> groupBy,
        List<ProjectionExpression> projections,
        List<OrderingExpression> orderings,
        IReadOnlyDictionary<string, IAnnotation>? annotations,
        SqlAliasManager sqlAliasManager)
        : this(
            alias, tables, predicate: null, groupBy: groupBy, having: null, projections: projections, distinct: false, orderings: orderings,
            offset: null,
            limit: null, tags: new HashSet<string>(),
            annotations: annotations, sqlAliasManager: sqlAliasManager, isMutable: true)
    {
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public SelectExpression(
        List<TableExpressionBase> tables,
        Expression projection,
        List<(ColumnExpression Column, ValueComparer Comparer)> identifier,
        SqlAliasManager sqlAliasManager)
        : base(null)
    {
        _tables = tables;
        _projectionMapping[new ProjectionMember()] = projection;
        _identifier = identifier;
        _sqlAliasManager = sqlAliasManager;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public SelectExpression(SqlExpression projection, SqlAliasManager sqlAliasManager)
        : this(tables: [], projection, identifier: [], sqlAliasManager)
    {
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    // Immutable selects no longer need to create tables, so no need for an alias manager (note that in the long term, SelectExpression
    // should have an alias manager at all, so this is temporary).
    [EntityFrameworkInternal]
    public static SelectExpression CreateImmutable(
        string alias,
        List<TableExpressionBase> tables,
        List<ProjectionExpression> projection,
        SqlAliasManager sqlAliasManager)
        => new(
            alias, tables, predicate: null, groupBy: [], having: null, projections: projection, distinct: false, orderings: [],
            offset: null, limit: null,
            tags: new HashSet<string>(), sqlAliasManager: sqlAliasManager, annotations: new Dictionary<string, IAnnotation>(),
            isMutable: false);

    /// <summary>
    ///     The list of tags applied to this <see cref="SelectExpression" />.
    /// </summary>
    public ISet<string> Tags { get; private set; } = new HashSet<string>();

    /// <summary>
    ///     A bool value indicating if DISTINCT is applied to projection of this <see cref="SelectExpression" />.
    /// </summary>
    public bool IsDistinct { get; set; }

    /// <summary>
    ///     The list of expressions being projected out from the result set.
    /// </summary>
    public IReadOnlyList<ProjectionExpression> Projection
        => _projection;

    /// <summary>
    ///     The list of tables sources used to generate the result set.
    /// </summary>
    public IReadOnlyList<TableExpressionBase> Tables
        => _tables;

    /// <summary>
    ///     The WHERE predicate for the SELECT.
    /// </summary>
    public SqlExpression? Predicate { get; private set; }

    /// <summary>
    ///     The SQL GROUP BY clause for the SELECT.
    /// </summary>
    public IReadOnlyList<SqlExpression> GroupBy
        => _groupBy;

    /// <summary>
    ///     The HAVING predicate for the SELECT when <see cref="GroupBy" /> clause exists.
    /// </summary>
    public SqlExpression? Having { get; private set; }

    /// <summary>
    ///     The list of orderings used to sort the result set.
    /// </summary>
    public IReadOnlyList<OrderingExpression> Orderings
        => _orderings;

    /// <summary>
    ///     The limit applied to the number of rows in the result set.
    /// </summary>
    public SqlExpression? Limit { get; private set; }

    /// <summary>
    ///     The offset to skip rows from the result set.
    /// </summary>
    public SqlExpression? Offset { get; private set; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public void SetTables(IReadOnlyList<TableExpressionBase> tables)
    {
        Check.DebugAssert(IsMutable, "Attempt to mutate an immutable SelectExpression");
        _tables.Clear();
        _tables.AddRange(tables);
    }

    /// <summary>
    ///     Applies a given set of tags.
    /// </summary>
    /// <param name="tags">A list of tags to apply.</param>
    public void ApplyTags(ISet<string> tags)
        => Tags = tags;

    /// <summary>
    ///     Applies DISTINCT operator to the projections of the <see cref="SelectExpression" />.
    /// </summary>
    public void ApplyDistinct()
    {
        if (_clientProjections.Count > 0
            && _clientProjections.Any(e => e is ShapedQueryExpression { ResultCardinality: ResultCardinality.Enumerable }))
        {
            throw new InvalidOperationException(RelationalStrings.DistinctOnCollectionNotSupported);
        }

        if (Limit is SqlConstantExpression { Value: 1 })
        {
            return;
        }

        if (Limit != null
            || Offset != null)
        {
            PushdownIntoSubquery();
        }

        IsDistinct = true;

        if (_identifier.Count > 0)
        {
            var typeProjectionIdentifiers = new List<ColumnExpression>();
            var typeProjectionValueComparers = new List<ValueComparer>();
            var otherExpressions = new List<SqlExpression>();
            var nonProcessableExpressionFound = false;

            var projections = _clientProjections.Count > 0 ? _clientProjections : _projectionMapping.Values.ToList();
            foreach (var projection in projections)
            {
                switch (projection)
                {
                    case StructuralTypeProjectionExpression { StructuralType: IEntityType entityType } entityProjection
                        when entityType.IsMappedToJson():
                    {
                        // For JSON owned entities, the identifier is the key that was generated when we convert from json to query root
                        // (OPENJSON, json_each, etc), but we can't use it for distinct, as it would warp the results.
                        // Instead, we will treat every non-key property as identifier.

                        foreach (var property in entityType.GetDeclaredProperties().Where(p => !p.IsPrimaryKey()))
                        {
                            typeProjectionIdentifiers.Add(entityProjection.BindProperty(property));
                            typeProjectionValueComparers.Add(property.GetKeyValueComparer());
                        }

                        break;
                    }

                    case StructuralTypeProjectionExpression { StructuralType: IEntityType entityType } entityProjection
                        when !entityType.IsMappedToJson():
                    {
                        var primaryKey = entityType.FindPrimaryKey();
                        // We know that there are existing identifiers (see condition above); we know we must have a key since a keyless
                        // entity type would have wiped the identifiers when generating the join.
                        Check.DebugAssert(primaryKey != null, "primary key is null.");

                        foreach (var property in primaryKey.Properties)
                        {
                            typeProjectionIdentifiers.Add(entityProjection.BindKeyProperty(property));
                            typeProjectionValueComparers.Add(property.GetKeyValueComparer());
                        }

                        break;
                    }

                    case StructuralTypeProjectionExpression { StructuralType: IComplexType } complexTypeProjection:
                        // When distinct is applied to complex types, all columns - including ones in nested complex types - become
                        // the identifier. Any JSON complex types found will simply have its single container column added like any
                        // other column.
                        ProcessComplexType(complexTypeProjection);

                        void ProcessComplexType(StructuralTypeProjectionExpression complexTypeProjection)
                        {
                            var complexType = (IComplexType)complexTypeProjection.StructuralType;

                            foreach (var property in complexType.GetProperties())
                            {
                                typeProjectionIdentifiers.Add(complexTypeProjection.BindProperty(property));
                                typeProjectionValueComparers.Add(property.GetKeyValueComparer());
                            }

                            foreach (var complexProperty in complexType.GetComplexProperties())
                            {
                                switch (complexTypeProjection.BindComplexProperty(complexProperty))
                                {
                                    // Non-JSON non-collection type (table splitting): recurse inside and process all properties,
                                    // as each property is mapped to its own column.
                                    case StructuralTypeShaperExpression
                                    {
                                        ValueBufferExpression: StructuralTypeProjectionExpression projection
                                    }:
                                        ProcessComplexType(projection);
                                        continue;

                                    // We have a JSON-mapped complex type.
                                    // Ideally, we'd simply add the JSON container column to the identifiers list - just like for
                                    // any regular property - but JSON columns aren't currently supported as identifiers (#36421).
                                    case StructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression }:
                                    case CollectionResultExpression { QueryExpression: JsonQueryExpression }:
                                        nonProcessableExpressionFound = true;
                                        continue;

                                    default:
                                        throw new UnreachableException(
                                            "Unexpected complex property binding when processing identifiers for Distinct.");
                                }
                            }
                        }

                        break;

                    case JsonQueryExpression { StructuralType: IEntityType entityType } jsonQueryExpression:
                        if (jsonQueryExpression.IsCollection)
                        {
                            throw new InvalidOperationException(RelationalStrings.DistinctOnCollectionNotSupported);
                        }

                        var primaryKeyProperties = entityType.FindPrimaryKey()!.Properties;
                        var primaryKeyPropertiesCount = jsonQueryExpression.IsCollection
                            ? primaryKeyProperties.Count - 1
                            : primaryKeyProperties.Count;

                        for (var i = 0; i < primaryKeyPropertiesCount; i++)
                        {
                            var keyProperty = primaryKeyProperties[i];
                            typeProjectionIdentifiers.Add((ColumnExpression)jsonQueryExpression.BindProperty(keyProperty));
                            typeProjectionValueComparers.Add(keyProperty.GetKeyValueComparer());
                        }

                        break;

                    // We have a JSON-mapped complex type.
                    // Ideally, we'd simply add the JSON container column to the identifiers list - just like for
                    // any regular property - but JSON columns aren't currently supported as identifiers (#36421).
                    case JsonQueryExpression jsonQueryExpression:
                        nonProcessableExpressionFound = true;
                        break;

                    case SqlExpression sqlExpression:
                        otherExpressions.Add(sqlExpression);
                        break;

                    default:
                        nonProcessableExpressionFound = true;
                        break;
                }
            }

            if (nonProcessableExpressionFound)
            {
                _identifier.Clear();
            }
            else
            {
                var allOtherExpressions = typeProjectionIdentifiers.Concat(otherExpressions).ToList();
                if (!_identifier.All(e => allOtherExpressions.Contains(e.Column)))
                {
                    _identifier.Clear();
                    if (otherExpressions.Count == 0)
                    {
                        // If there are no other expressions then we can use all entityProjectionIdentifiers
                        _identifier.AddRange(typeProjectionIdentifiers.Zip(typeProjectionValueComparers));
                    }
                    else if (otherExpressions.All(e => e is ColumnExpression))
                    {
                        _identifier.AddRange(typeProjectionIdentifiers.Zip(typeProjectionValueComparers));
                        _identifier.AddRange(otherExpressions.Select(e => ((ColumnExpression)e, e.TypeMapping!.KeyComparer)));
                    }
                }
            }
        }

        ClearOrdering();
    }

    /// <summary>
    ///     Adds expressions from projection mapping to projection ignoring the shaper expression. This method should only be used
    ///     when populating projection in subquery.
    /// </summary>
    public void ApplyProjection()
    {
        if (!IsMutable)
        {
            throw new InvalidOperationException("Applying projection on already finalized select expression");
        }

        IsMutable = false;
        if (_clientProjections.Count > 0)
        {
            for (var i = 0; i < _clientProjections.Count; i++)
            {
                switch (_clientProjections[i])
                {
                    case StructuralTypeProjectionExpression projection:
                        AddStructuralTypeProjection(projection);
                        break;

                    case SqlExpression sqlExpression:
                        AddToProjection(sqlExpression, _aliasForClientProjections[i]);
                        break;

                    default:
                        throw new InvalidOperationException(
                            "Invalid type of projection to add when not associated with shaper expression.");
                }
            }

            _clientProjections.Clear();
        }
        else
        {
            foreach (var (_, expression) in _projectionMapping)
            {
                if (expression is StructuralTypeProjectionExpression projection)
                {
                    AddStructuralTypeProjection(projection);
                }
                else
                {
                    AddToProjection((SqlExpression)expression);
                }
            }

            _projectionMapping.Clear();
        }

        void AddStructuralTypeProjection(StructuralTypeProjectionExpression projection)
        {
            ProcessTypeProjection(projection);

            void ProcessTypeProjection(StructuralTypeProjectionExpression projection)
            {
                foreach (var property in projection.StructuralType.GetPropertiesInHierarchy())
                {
                    AddToProjection(projection.BindProperty(property), alias: null);
                }

                foreach (var complexProperty in GetAllComplexPropertiesInHierarchy(projection.StructuralType))
                {
                    if (complexProperty.IsCollection)
                    {
                        throw new NotImplementedException(); // #36296
                    }

                    var propertyShaper = (StructuralTypeShaperExpression)projection.BindComplexProperty(complexProperty);

                    ProcessTypeProjection((StructuralTypeProjectionExpression)propertyShaper.ValueBufferExpression);
                }
            }

            if (projection.DiscriminatorExpression != null)
            {
                AddToProjection(projection.DiscriminatorExpression, DiscriminatorColumnAlias);
            }
        }
    }

    /// <summary>
    ///     Adds expressions from projection mapping to projection and generate updated shaper expression for materialization.
    /// </summary>
    /// <param name="shaperExpression">Current shaper expression which will shape results of this select expression.</param>
    /// <param name="resultCardinality">The result cardinality of this query expression.</param>
    /// <param name="querySplittingBehavior">The query splitting behavior to use when applying projection for nested collections.</param>
    /// <returns>Returns modified shaper expression to shape results of this select expression.</returns>
    public Expression ApplyProjection(
        Expression shaperExpression,
        ResultCardinality resultCardinality,
        QuerySplittingBehavior querySplittingBehavior)
    {
        if (!IsMutable)
        {
            throw new InvalidOperationException("Applying projection on already finalized select expression");
        }

        IsMutable = false;
        if (shaperExpression is RelationalGroupByShaperExpression relationalGroupByShaperExpression)
        {
            // This is final GroupBy operation
            Check.DebugAssert(_groupBy.Count > 0, "The selectExpression doesn't have grouping terms.");

            if (_clientProjections.Count == 0)
            {
                // Force client projection because we would be injecting keys and client-side key comparison
                var mapping = ConvertProjectionMappingToClientProjections(_projectionMapping);
                var innerShaperExpression = new ProjectionMemberToIndexConvertingExpressionVisitor(this, mapping).Visit(
                    relationalGroupByShaperExpression.ElementSelector);
                shaperExpression = new RelationalGroupByShaperExpression(
                    relationalGroupByShaperExpression.KeySelector,
                    innerShaperExpression,
                    relationalGroupByShaperExpression.GroupingEnumerable,
                    relationalGroupByShaperExpression.ResultSelector)
                {
                    OwningSelectExpression = relationalGroupByShaperExpression.OwningSelectExpression
                };
            }

            // Convert GroupBy to OrderBy
            foreach (var groupingTerm in _groupBy)
            {
                AppendOrdering(new OrderingExpression(groupingTerm, ascending: true));
            }

            _groupBy.Clear();
            // We do processing of adding key terms to projection when applying projection so we can move offsets for other
            // projections correctly
        }

        if (_clientProjections.Count > 0)
        {
            EntityShaperNullableMarkingExpressionVisitor? entityShaperNullableMarkingExpressionVisitor = null;
            CloningExpressionVisitor? cloningExpressionVisitor = null;
            var pushdownOccurred = false;
            var containsCollection = false;
            var containsSingleResult = false;
            var jsonClientProjectionsCount = 0;

            foreach (var projection in _clientProjections)
            {
                switch (projection)
                {
                    case ShapedQueryExpression { ResultCardinality: ResultCardinality.Enumerable }:
                        containsCollection = true;
                        break;

                    case ShapedQueryExpression { ResultCardinality: ResultCardinality.Single or ResultCardinality.SingleOrDefault }:
                        containsSingleResult = true;
                        break;

                    case JsonQueryExpression:
                        jsonClientProjectionsCount++;
                        break;
                }
            }

            if (containsSingleResult
                || (querySplittingBehavior == QuerySplittingBehavior.SingleQuery && containsCollection))
            {
                // Pushdown outer since we will be adding join to this
                // For grouping query pushdown will not occur since we don't allow this terms to compose (yet!).
                if (Limit != null
                    || Offset != null
                    || IsDistinct
                    || GroupBy.Count > 0)
                {
                    PushdownIntoSubqueryInternal();
                    pushdownOccurred = true;
                }

                entityShaperNullableMarkingExpressionVisitor = new EntityShaperNullableMarkingExpressionVisitor();
            }

            if (querySplittingBehavior == QuerySplittingBehavior.SplitQuery
                && (containsSingleResult || containsCollection))
            {
                // SingleResult can lift collection from inner

                // Specifically for here, we want to avoid cloning the client projection; if we do, when applying the projection on the
                // cloned inner query we go into an endless recursion.

                // Note that we create a CloningExpressionVisitor without a SQL alias manager - this means that aliases won't get uniquified
                // as expressions are being cloned. Since we're cloning here to get a completely separate (split) query, that makes sense
                // as we don't want aliases to be unique across different queries (but in other contexts, when the cloned fragment gets
                // integrated back into the same query (e.g. GroupBy) we do want to uniquify aliases).
                cloningExpressionVisitor = new CloningExpressionVisitor(sqlAliasManager: null, cloneClientProjections: false);
            }

            var earlierClientProjectionCount = _clientProjections.Count;
            var newClientProjections = new List<Expression>();
            var clientProjectionIndexMap = new List<object>();
            var remappingRequired = false;

            if (shaperExpression is RelationalGroupByShaperExpression groupByShaper)
            {
                // We need to add key to projection and generate key selector in terms of projectionBindings
                var projectionBindingMap = new Dictionary<SqlExpression, Expression>();
                var keySelector = AddGroupByKeySelectorToProjection(
                    this, newClientProjections, projectionBindingMap, groupByShaper.KeySelector);
                var (keyIdentifier, keyIdentifierValueComparers) = GetIdentifierAccessor(
                    this, newClientProjections, projectionBindingMap,
                    _groupIdentifier is null
                        ? _identifier.Select(e => ((SqlExpression)e.Column, e.Comparer))
                        : [(_groupIdentifier, _groupIdentifier.TypeMapping!.KeyComparer)]);
                // ApplyGrouping only sets this aside when it replaced the identifier with the grouping terms; when the identifier was
                // already part of the key (e.g. grouping by the primary key) it left it alone, and there's nothing to restore.
                if (_preGroupByIdentifier is not null)
                {
                    _identifier.Clear();
                    _identifier.AddRange(_preGroupByIdentifier);
                    _preGroupByIdentifier.Clear();
                }

                Expression AddGroupByKeySelectorToProjection(
                    SelectExpression selectExpression,
                    List<Expression> clientProjectionList,
                    Dictionary<SqlExpression, Expression> projectionBindingMap,
                    Expression keySelector)
                {
                    switch (keySelector)
                    {
                        case SqlExpression sqlExpression:
                        {
                            var index = selectExpression.AddToProjection(sqlExpression);
                            var clientProjectionToAdd = Constant(index);
                            var existingIndex = clientProjectionList.FindIndex(e
                                => ExpressionEqualityComparer.Instance.Equals(e, clientProjectionToAdd));
                            if (existingIndex == -1)
                            {
                                clientProjectionList.Add(clientProjectionToAdd);
                                existingIndex = clientProjectionList.Count - 1;
                            }

                            // The key identifier reads the value as nullable so that a null key doesn't throw.
                            var projectionBindingExpression = new ProjectionBindingExpression(
                                selectExpression, existingIndex, sqlExpression.Type.MakeNullable());
                            projectionBindingMap[sqlExpression] = projectionBindingExpression;
                            return sqlExpression.Type.IsNullableType()
                                ? projectionBindingExpression
                                : Convert(projectionBindingExpression, sqlExpression.Type);
                        }

                        case NewExpression newExpression:
                            var newArguments = new Expression[newExpression.Arguments.Count];
                            for (var i = 0; i < newExpression.Arguments.Count; i++)
                            {
                                var newArgument = AddGroupByKeySelectorToProjection(
                                    selectExpression, clientProjectionList, projectionBindingMap, newExpression.Arguments[i]);
                                newArguments[i] = newExpression.Arguments[i].Type != newArgument.Type
                                    ? Convert(newArgument, newExpression.Arguments[i].Type)
                                    : newArgument;
                            }

                            return newExpression.Update(newArguments);

                        case MemberInitExpression memberInitExpression:
                            var updatedNewExpression = AddGroupByKeySelectorToProjection(
                                selectExpression, clientProjectionList, projectionBindingMap, memberInitExpression.NewExpression);
                            var newBindings = new MemberBinding[memberInitExpression.Bindings.Count];
                            for (var i = 0; i < newBindings.Length; i++)
                            {
                                var memberAssignment = (MemberAssignment)memberInitExpression.Bindings[i];
                                var newAssignmentExpression = AddGroupByKeySelectorToProjection(
                                    selectExpression, clientProjectionList, projectionBindingMap, memberAssignment.Expression);
                                newBindings[i] = memberAssignment.Update(
                                    memberAssignment.Expression.Type != newAssignmentExpression.Type
                                        ? Convert(newAssignmentExpression, memberAssignment.Expression.Type)
                                        : newAssignmentExpression);
                            }

                            return memberInitExpression.Update((NewExpression)updatedNewExpression, newBindings);

                        case UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unaryExpression:
                        {
                            // Also adds the operand to projectionBindingMap, which the nullable read below comes from.
                            var operand = AddGroupByKeySelectorToProjection(
                                selectExpression, clientProjectionList, projectionBindingMap, unaryExpression.Operand);

                            // A nullable or reference-type (e.g. object) key over a SQL expression with a non-nullable CLR type;
                            // converting through the non-nullable operand would throw for a null key.
                            if (unaryExpression is { Operand: SqlExpression sqlOperand, Method: null }
                                && (unaryExpression.Type == sqlOperand.Type.MakeNullable() || !unaryExpression.Type.IsValueType))
                            {
                                var nullableRead = projectionBindingMap[sqlOperand];
                                return nullableRead.Type == unaryExpression.Type ? nullableRead : unaryExpression.Update(nullableRead);
                            }

                            return unaryExpression.Update(operand);
                        }

                        case StructuralTypeShaperExpression
                        {
                            ValueBufferExpression: StructuralTypeProjectionExpression projection
                        } shaper:
                        {
                            var clientProjectionToAdd = AddStructuralTypeProjection(projection);
                            var existingIndex = clientProjectionList.FindIndex(e
                                => ExpressionEqualityComparer.Instance.Equals(e, clientProjectionToAdd));
                            if (existingIndex == -1)
                            {
                                clientProjectionList.Add(clientProjectionToAdd);
                                existingIndex = clientProjectionList.Count - 1;
                            }

                            return shaper.Update(
                                new ProjectionBindingExpression(selectExpression, existingIndex, typeof(ValueBuffer)));
                        }

                        default:
                            throw new InvalidOperationException(
                                RelationalStrings.InvalidKeySelectorForGroupBy(keySelector, keySelector.GetType()));
                    }
                }

                static (Expression, IReadOnlyList<ValueComparer>) GetIdentifierAccessor(
                    SelectExpression selectExpression,
                    List<Expression> clientProjectionList,
                    Dictionary<SqlExpression, Expression> projectionBindingMap,
                    IEnumerable<(SqlExpression Column, ValueComparer Comparer)> identifyingProjection)
                {
                    var updatedExpressions = new List<Expression>();
                    var comparers = new List<ValueComparer>();
                    foreach (var (column, comparer) in identifyingProjection)
                    {
                        if (!projectionBindingMap.TryGetValue(column, out var mappedExpression))
                        {
                            var index = selectExpression.AddToProjection(column);
                            var clientProjectionToAdd = Constant(index);
                            var existingIndex = clientProjectionList.FindIndex(e
                                => ExpressionEqualityComparer.Instance.Equals(e, clientProjectionToAdd));
                            if (existingIndex == -1)
                            {
                                clientProjectionList.Add(clientProjectionToAdd);
                                existingIndex = clientProjectionList.Count - 1;
                            }

                            mappedExpression = new ProjectionBindingExpression(selectExpression, existingIndex, column.Type.MakeNullable());
                        }

                        // Unlike a collection's identifiers, these are the grouping's key, which LINQ compares as the model values
                        // it materializes to: a converter reading different database values as the same one puts their rows in
                        // one grouping. So they're read through the converter, rather than as provider values.
                        updatedExpressions.Add(
                            mappedExpression.Type.IsValueType
                                ? Convert(mappedExpression, typeof(object))
                                : mappedExpression);
                        comparers.Add(comparer);
                    }

                    return (NewArrayInit(typeof(object), updatedExpressions), comparers);
                }

                remappingRequired = true;
                shaperExpression = new RelationalGroupByResultExpression(
                    keyIdentifier, keyIdentifierValueComparers, keySelector, groupByShaper.ElementSelector,
                    groupByShaper.ResultSelector);
            }

            SelectExpression? baseSelectExpression = null;
            if (querySplittingBehavior == QuerySplittingBehavior.SplitQuery && containsCollection)
            {
                // Needs to happen after converting final GroupBy so we clone correct form.
                baseSelectExpression = (SelectExpression)cloningExpressionVisitor!.Visit(this);
                // We mark this as mutable because the split query will combine into this and take it over.
                baseSelectExpression.IsMutable = true;
                if (resultCardinality is ResultCardinality.Single or ResultCardinality.SingleOrDefault)
                {
                    // Update limit since split queries don't need limit 2
                    if (pushdownOccurred)
                    {
                        UpdateLimit((SelectExpression)baseSelectExpression.Tables[0]);
                    }
                    else
                    {
                        UpdateLimit(baseSelectExpression);
                    }

                    static void UpdateLimit(SelectExpression selectExpression)
                    {
                        if (selectExpression.Limit is SqlConstantExpression { Value: 2 } limitConstantExpression)
                        {
                            selectExpression.Limit = new SqlConstantExpression(1, limitConstantExpression.TypeMapping);
                        }
                    }
                }
            }

            for (var i = 0; i < _clientProjections.Count; i++)
            {
                if (i == earlierClientProjectionCount)
                {
                    // Since we lift nested client projections for single results up, we may need to re-clone the baseSelectExpression
                    // again so it does contain the single result subquery too. We erase projections for it since it would be non-empty.
                    earlierClientProjectionCount = _clientProjections.Count;
                    if (cloningExpressionVisitor != null)
                    {
                        baseSelectExpression = (SelectExpression)cloningExpressionVisitor.Visit(this);
                        baseSelectExpression.IsMutable = true;
                        baseSelectExpression._projection.Clear();
                    }
                }

                var value = _clientProjections[i];
                switch (value)
                {
                    case StructuralTypeProjectionExpression projection:
                    {
                        var result = AddStructuralTypeProjection(projection);
                        newClientProjections.Add(result);
                        clientProjectionIndexMap.Add(newClientProjections.Count - 1);

                        break;
                    }

                    case JsonQueryExpression jsonQueryExpression:
                    {
                        var jsonProjectionResult = AddJsonProjection(jsonQueryExpression);
                        newClientProjections.Add(jsonProjectionResult);
                        clientProjectionIndexMap.Add(newClientProjections.Count - 1);

                        break;
                    }

                    case SqlExpression sqlExpression:
                    {
                        var result = Constant(AddToProjection(sqlExpression, _aliasForClientProjections[i]));
                        newClientProjections.Add(result);
                        clientProjectionIndexMap.Add(newClientProjections.Count - 1);

                        break;
                    }

                    case ShapedQueryExpression
                    {
                        ResultCardinality: ResultCardinality.Single or ResultCardinality.SingleOrDefault
                    } shapedQueryExpression:
                    {
                        var innerShaperExpression = LowerSingleResultSubqueryCore(
                            shapedQueryExpression,
                            (projection, alias) =>
                            {
                                _clientProjections.Add(projection);
                                _aliasForClientProjections.Add(alias);
                                return _clientProjections.Count - 1;
                            },
                            entityShaperNullableMarkingExpressionVisitor!);
                        clientProjectionIndexMap.Add(innerShaperExpression);
                        remappingRequired = true;
                        break;
                    }

                    case ShapedQueryExpression { ResultCardinality: ResultCardinality.Enumerable } shapedQueryExpression:
                    {
                        var innerSelectExpression = (SelectExpression)shapedQueryExpression.QueryExpression;
                        if (_identifier.Count == 0
                            || innerSelectExpression._identifier.Count == 0)
                        {
                            throw new InvalidOperationException(
                                RelationalStrings.InsufficientInformationToIdentifyElementOfCollectionJoin);
                        }

                        var innerShaperExpression = shapedQueryExpression.ShaperExpression;
                        if (innerSelectExpression._clientProjections.Count == 0)
                        {
                            var mapping = innerSelectExpression.ConvertProjectionMappingToClientProjections(
                                innerSelectExpression._projectionMapping);
                            innerShaperExpression =
                                new ProjectionMemberToIndexConvertingExpressionVisitor(innerSelectExpression, mapping)
                                    .Visit(innerShaperExpression);
                        }

                        if (querySplittingBehavior == QuerySplittingBehavior.SplitQuery)
                        {
                            var outerSelectExpression = (SelectExpression)cloningExpressionVisitor!.Visit(baseSelectExpression!);

                            // Inject deterministic orderings (the identifier columns) to both the main query and the split query.
                            // Note that just below we pushdown the split query if it has limit/offset/distinct/groupby; this ensures
                            // that the orderings are also propagated to that split subquery if it has limit/offset, which ensures that
                            // that subquery returns the same rows as the main query (#26808)
                            var actualParentIdentifier = _identifier.Take(outerSelectExpression._identifier.Count).ToList();
                            for (var j = 0; j < actualParentIdentifier.Count; j++)
                            {
                                AppendOrderingInternal(new OrderingExpression(actualParentIdentifier[j].Column, ascending: true));
                                outerSelectExpression.AppendOrderingInternal(
                                    new OrderingExpression(outerSelectExpression._identifier[j].Column, ascending: true));

                                // If the limit/offset was already pushed down into a subquery (e.g. because a reference navigation
                                // was joined after Skip/Take), the orderings above only reach the outer query, and the subquery
                                // that selects the page can still return different rows for the main and the split query (#39206).
                                AppendIdentifierOrderingToPagedSubquery(actualParentIdentifier[j].Column);
                                outerSelectExpression.AppendIdentifierOrderingToPagedSubquery(
                                    outerSelectExpression._identifier[j].Column);
                            }

                            if (outerSelectExpression.Limit != null
                                || outerSelectExpression.Offset != null
                                || outerSelectExpression.IsDistinct
                                || outerSelectExpression._groupBy.Count > 0)
                            {
                                // We do pushdown after making sure that inner contains references to outer only
                                // so that when we do pushdown, we can update inner and maintain graph
                                var sqlRemappingVisitor = outerSelectExpression.PushdownIntoSubqueryInternal();
                                innerSelectExpression = sqlRemappingVisitor.Remap(innerSelectExpression);
                            }

                            var containsOrdering = innerSelectExpression.Orderings.Count > 0;
                            List<OrderingExpression>? orderingsToBeErased = null;
                            if (containsOrdering
                                && innerSelectExpression.Limit == null
                                && innerSelectExpression.Offset == null)
                            {
                                orderingsToBeErased = innerSelectExpression.Orderings.ToList();
                            }

                            var parentIdentifier = GetIdentifierAccessor(this, newClientProjections, actualParentIdentifier).Item1;

                            outerSelectExpression.AddJoin(
                                JoinType.CrossApply, ref innerSelectExpression, out var pushdownOccurredWhenJoining);
                            outerSelectExpression._clientProjections.AddRange(innerSelectExpression._clientProjections);
                            outerSelectExpression._aliasForClientProjections.AddRange(innerSelectExpression._aliasForClientProjections);
                            innerSelectExpression = outerSelectExpression;

                            // Copy over any nested ordering if there were any
                            if (containsOrdering)
                            {
                                var collectionJoinedInnerTable = ((JoinExpressionBase)innerSelectExpression._tables[^1]).Table;
                                var innerOrderingExpressions = new List<OrderingExpression>();
                                if (orderingsToBeErased != null)
                                {
                                    // Ordering was present but erased so we add again
                                    if (pushdownOccurredWhenJoining)
                                    {
                                        // We lift from inner subquery if pushdown occurred with ordering erased
                                        var subquery = (SelectExpression)collectionJoinedInnerTable;
                                        foreach (var ordering in orderingsToBeErased)
                                        {
                                            innerOrderingExpressions.Add(
                                                new OrderingExpression(
                                                    subquery.GenerateOuterColumn(
                                                        collectionJoinedInnerTable.GetRequiredAlias(), ordering.Expression),
                                                    ordering.IsAscending));
                                        }
                                    }
                                    else
                                    {
                                        // We copy from inner if pushdown did not happen but ordering was left behind when
                                        // generating join
                                        innerOrderingExpressions.AddRange(orderingsToBeErased);
                                    }
                                }
                                else
                                {
                                    // If orderings were not erased then they must be present in inner
                                    GetOrderingsFromInnerTable(collectionJoinedInnerTable, innerOrderingExpressions);
                                }

                                foreach (var ordering in innerOrderingExpressions)
                                {
                                    innerSelectExpression.AppendOrdering(ordering);
                                }
                            }

                            innerShaperExpression = innerSelectExpression.ApplyProjection(
                                innerShaperExpression, shapedQueryExpression.ResultCardinality, querySplittingBehavior);

                            var (childIdentifier, childIdentifierValueComparers) = GetIdentifierAccessor(
                                innerSelectExpression,
                                innerSelectExpression._clientProjections,
                                innerSelectExpression._identifier.Take(_identifier.Count));

                            var result = new SplitCollectionInfo(
                                parentIdentifier, childIdentifier, childIdentifierValueComparers,
                                innerSelectExpression, innerShaperExpression);
                            clientProjectionIndexMap.Add(result);
                        }
                        else
                        {
                            var parentIdentifierList = _identifier.Except(_childIdentifiers, IdentifierComparerInstance).ToList();
                            var (parentIdentifier, parentIdentifierValueComparers) = GetIdentifierAccessor(
                                this, newClientProjections, parentIdentifierList);
                            var (outerIdentifier, outerIdentifierValueComparers) = GetIdentifierAccessor(
                                this, newClientProjections, _identifier);

                            foreach (var identifier in _identifier)
                            {
                                AppendOrdering(new OrderingExpression(identifier.Column, ascending: true));
                            }

                            innerShaperExpression = innerSelectExpression.ApplyProjection(
                                innerShaperExpression, shapedQueryExpression.ResultCardinality, querySplittingBehavior);

                            var containsOrdering = innerSelectExpression.Orderings.Count > 0;
                            List<OrderingExpression>? orderingsToBeErased = null;
                            if (containsOrdering
                                && innerSelectExpression.Limit == null
                                && innerSelectExpression.Offset == null)
                            {
                                orderingsToBeErased = innerSelectExpression.Orderings.ToList();
                            }

                            AddJoin(JoinType.OuterApply, ref innerSelectExpression, out var pushdownOccurredWhenJoining);

                            // Copy over any nested ordering if there were any
                            if (containsOrdering)
                            {
                                var collectionJoinedInnerTable = innerSelectExpression._tables[0];
                                var innerOrderingExpressions = new List<OrderingExpression>();
                                if (orderingsToBeErased != null)
                                {
                                    // Ordering was present but erased so we add again
                                    if (pushdownOccurredWhenJoining)
                                    {
                                        // We lift from inner subquery if pushdown occurred with ordering erased
                                        var subquery = (SelectExpression)collectionJoinedInnerTable;
                                        foreach (var ordering in orderingsToBeErased)
                                        {
                                            innerOrderingExpressions.Add(
                                                new OrderingExpression(
                                                    subquery.GenerateOuterColumn(
                                                        collectionJoinedInnerTable.GetRequiredAlias(), ordering.Expression),
                                                    ordering.IsAscending));
                                        }
                                    }
                                    else
                                    {
                                        // We copy from inner if pushdown did not happen but ordering was left behind when
                                        // generating join
                                        innerOrderingExpressions.AddRange(orderingsToBeErased);
                                    }
                                }
                                else
                                {
                                    // If orderings were not erased then they must be present in inner
                                    GetOrderingsFromInnerTable(collectionJoinedInnerTable, innerOrderingExpressions);
                                }

                                foreach (var ordering in innerOrderingExpressions)
                                {
                                    AppendOrdering(ordering.Update(MakeNullable(ordering.Expression, nullable: true)));
                                }
                            }

                            innerShaperExpression = CopyProjectionToOuter(innerSelectExpression, innerShaperExpression);
                            var (selfIdentifier, selfIdentifierValueComparers) = GetIdentifierAccessor(
                                this,
                                newClientProjections,
                                innerSelectExpression._identifier
                                    .Except(innerSelectExpression._childIdentifiers, IdentifierComparerInstance)
                                    .Select(e => (e.Column.MakeNullable(), e.Comparer)));

                            var collectionJoinPredicate = (_tables[^1] as PredicateJoinExpressionBase)?.JoinPredicate;
                            var hasOrderingForJoinKey = false;
                            var hasOrderingForNonJoinKey = false;
                            OrderingExpression? pendingOrdering = null;
                            foreach (var (identifierColumn, identifierComparer) in innerSelectExpression._identifier)
                            {
                                var updatedColumn = identifierColumn.MakeNullable();
                                _childIdentifiers.Add((updatedColumn, identifierComparer));

                                // We omit the last ordering as an optimization
                                var orderingExpression = new OrderingExpression(updatedColumn, ascending: true);

                                if (!_orderings.Any(o => o.Expression.Equals(updatedColumn)))
                                {
                                    if (pendingOrdering is not null)
                                    {
                                        if (orderingExpression.Equals(pendingOrdering))
                                        {
                                            continue;
                                        }

                                        AppendOrderingInternal(pendingOrdering);
                                        TrackOrdering(pendingOrdering.Expression);
                                    }

                                    pendingOrdering = orderingExpression;
                                }
                                else
                                {
                                    TrackOrdering(updatedColumn);
                                }
                            }

                            if (pendingOrdering is not null
                                && hasOrderingForJoinKey
                                && !hasOrderingForNonJoinKey)
                            {
                                // The pending identifier is the only ordering that discriminates elements within the collection.
                                AppendOrderingInternal(pendingOrdering);
                            }

                            void TrackOrdering(SqlExpression ordering)
                            {
                                if (collectionJoinPredicate is not null
                                    && IsJoinKeyColumn(collectionJoinPredicate, ordering))
                                {
                                    hasOrderingForJoinKey = true;
                                }
                                else
                                {
                                    hasOrderingForNonJoinKey = true;
                                }
                            }

                            static bool IsJoinKeyColumn(SqlExpression joinPredicate, SqlExpression column)
                                => joinPredicate switch
                                {
                                    SqlBinaryExpression { OperatorType: ExpressionType.Equal } binary
                                        => IsSameColumn(binary.Left, column) || IsSameColumn(binary.Right, column),
                                    SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } binary
                                        => IsJoinKeyColumn(binary.Left, column) || IsJoinKeyColumn(binary.Right, column),
                                    _ => false
                                };

                            static bool IsSameColumn(SqlExpression left, SqlExpression right)
                                => left is ColumnExpression leftColumn
                                    && right is ColumnExpression rightColumn
                                    && leftColumn.TableAlias == rightColumn.TableAlias
                                    && leftColumn.Name == rightColumn.Name;

                            var result = new SingleCollectionInfo(
                                parentIdentifier, outerIdentifier, selfIdentifier,
                                parentIdentifierValueComparers, outerIdentifierValueComparers, selfIdentifierValueComparers,
                                innerShaperExpression);
                            clientProjectionIndexMap.Add(result);
                        }

                        remappingRequired = true;

                        static (Expression, IReadOnlyList<ValueComparer>) GetIdentifierAccessor(
                            SelectExpression selectExpression,
                            List<Expression> clientProjectionList,
                            IEnumerable<(ColumnExpression Column, ValueComparer Comparer)> identifyingProjection)
                        {
                            var updatedExpressions = new List<Expression>();
                            var comparers = new List<ValueComparer>();
                            foreach (var (column, comparer) in identifyingProjection)
                            {
                                var index = selectExpression.AddToProjection(column, null);
                                var clientProjectionToAdd = Constant(index);
                                var existingIndex = clientProjectionList.FindIndex(e
                                    => ExpressionEqualityComparer.Instance.Equals(e, clientProjectionToAdd));
                                if (existingIndex == -1)
                                {
                                    clientProjectionList.Add(Constant(index));
                                    existingIndex = clientProjectionList.Count - 1;
                                }

                                var projectionBindingExpression = new ProjectionBindingExpression(
                                    selectExpression, existingIndex, column.Type.MakeNullable());

                                var (accessor, accessorComparer) = CreateIdentifierAccessor(
                                    projectionBindingExpression, column, comparer);
                                updatedExpressions.Add(
                                    accessor.Type.IsValueType
                                        ? Convert(accessor, typeof(object))
                                        : accessor);
                                comparers.Add(accessorComparer);
                            }

                            return (NewArrayInit(typeof(object), updatedExpressions), comparers);
                        }

                        break;
                    }

                    default:
                        throw new InvalidOperationException(value.GetType().ToString());
                }
            }

            if (remappingRequired)
            {
                shaperExpression = new ClientProjectionRemappingExpressionVisitor(clientProjectionIndexMap).Visit(shaperExpression);
            }

            _clientProjections = newClientProjections;
            _aliasForClientProjections.Clear();

            return shaperExpression;

            void GetOrderingsFromInnerTable(TableExpressionBase tableExpressionBase, List<OrderingExpression> orderings)
            {
                var tableAlias = tableExpressionBase.GetRequiredAlias();

                // If operation was converted to predicate join (inner/left join), then ordering will be in a RowNumberExpression
                if (tableExpressionBase is SelectExpression
                    {
                        Tables: [SelectExpression rowNumberSubquery],
                        Predicate: not null
                    } joinedSubquery
                    && rowNumberSubquery.Projection.Select(pe => pe.Expression)
                        .OfType<RowNumberExpression>().SingleOrDefault() is { } rowNumberExpression)
                {
                    var rowNumberSubqueryTableAlias = joinedSubquery.Tables.Single().GetRequiredAlias();
                    foreach (var partition in rowNumberExpression.Partitions)
                    {
                        orderings.Add(
                            new OrderingExpression(
                                joinedSubquery.GenerateOuterColumn(
                                    tableAlias,
                                    rowNumberSubquery.GenerateOuterColumn(rowNumberSubqueryTableAlias, partition)),
                                ascending: true));
                    }

                    foreach (var ordering in rowNumberExpression.Orderings)
                    {
                        orderings.Add(
                            new OrderingExpression(
                                joinedSubquery.GenerateOuterColumn(
                                    tableAlias,
                                    rowNumberSubquery.GenerateOuterColumn(rowNumberSubqueryTableAlias, ordering.Expression)),
                                ordering.IsAscending));
                    }
                }
                // If operation remained apply then ordering will be in the subquery
                else if (tableExpressionBase is SelectExpression { Orderings.Count: > 0 } collectionSelectExpression)
                {
                    foreach (var ordering in collectionSelectExpression.Orderings)
                    {
                        orderings.Add(
                            new OrderingExpression(
                                collectionSelectExpression.GenerateOuterColumn(tableAlias, ordering.Expression),
                                ordering.IsAscending));
                    }
                }
            }

            Expression CopyProjectionToOuter(SelectExpression innerSelectExpression, Expression innerShaperExpression)
            {
                var projectionIndexMap = new int[innerSelectExpression._projection.Count];
                for (var j = 0; j < projectionIndexMap.Length; j++)
                {
                    var projection = MakeNullable(innerSelectExpression._projection[j].Expression, nullable: true);
                    var index = AddToProjection(projection);
                    projectionIndexMap[j] = index;
                }

                var indexMap = new int[innerSelectExpression._clientProjections.Count];
                for (var j = 0; j < indexMap.Length; j++)
                {
                    var constantValue = ((ConstantExpression)innerSelectExpression._clientProjections[j]).Value!;
                    ConstantExpression remappedConstant;
                    switch (((ConstantExpression)innerSelectExpression._clientProjections[j]).Value!)
                    {
                        case Dictionary<IPropertyBase, int> entityDictionary:
                        {
                            var newDictionary = new Dictionary<IPropertyBase, int>(entityDictionary.Count);
                            foreach (var (property, value) in entityDictionary)
                            {
                                newDictionary[property] = projectionIndexMap[value];
                            }

                            remappedConstant = Constant(newDictionary);
                            break;
                        }

                        case JsonProjectionInfo jsonProjectionInfo:
                        {
                            var newKeyAccessInfo = new List<(IProperty?, int?, int?)>();
                            foreach (var (keyProperty, constantKeyValue, keyProjectionIndex) in jsonProjectionInfo.KeyAccessInfo)
                            {
                                newKeyAccessInfo.Add(
                                    (keyProperty, constantKeyValue,
                                        keyProjectionIndex != null ? projectionIndexMap[keyProjectionIndex.Value] : null));
                            }

                            // The outer projection still references the same underlying JSON column; only the
                            // index into the outer projection changes, so preserve JsonColumn for the shaper.
                            remappedConstant = Constant(
                                new JsonProjectionInfo(
                                    projectionIndexMap[jsonProjectionInfo.JsonColumnIndex],
                                    newKeyAccessInfo,
                                    jsonProjectionInfo.JsonColumn));
                            break;
                        }

                        case QueryableJsonProjectionInfo queryableJsonProjectionInfo:
                        {
                            var newPropertyIndexMap =
                                new Dictionary<IPropertyBase, int>(queryableJsonProjectionInfo.PropertyIndexMap.Count);
                            foreach (var (property, value) in queryableJsonProjectionInfo.PropertyIndexMap)
                            {
                                newPropertyIndexMap[property] = projectionIndexMap[value];
                            }

                            var newChildrenProjectionInfo = new List<(JsonProjectionInfo, INavigation)>();
                            foreach (var childProjectionInfo in queryableJsonProjectionInfo.ChildrenProjectionInfo)
                            {
                                var newKeyAccessInfo = new List<(IProperty?, int?, int?)>();
                                foreach (var (keyProperty, constantKeyValue, keyProjectionIndex) in childProjectionInfo.JsonProjectionInfo
                                             .KeyAccessInfo)
                                {
                                    newKeyAccessInfo.Add(
                                        (keyProperty, constantKeyValue,
                                            keyProjectionIndex != null ? projectionIndexMap[keyProjectionIndex.Value] : null));
                                }

                                newChildrenProjectionInfo.Add(
                                    (new JsonProjectionInfo(
                                            projectionIndexMap[childProjectionInfo.JsonProjectionInfo.JsonColumnIndex],
                                            newKeyAccessInfo,
                                            childProjectionInfo.JsonProjectionInfo.JsonColumn),
                                        childProjectionInfo.Navigation));
                            }

                            remappedConstant = Constant(
                                new QueryableJsonProjectionInfo(newPropertyIndexMap, newChildrenProjectionInfo));

                            break;
                        }

                        default:
                            remappedConstant = Constant(projectionIndexMap[(int)constantValue]);
                            break;
                    }

                    newClientProjections.Add(remappedConstant);
                    indexMap[j] = newClientProjections.Count - 1;
                }

                innerSelectExpression._clientProjections.Clear();
                innerSelectExpression._aliasForClientProjections.Clear();
                innerShaperExpression =
                    new ProjectionIndexRemappingExpressionVisitor(innerSelectExpression, this, indexMap).Visit(innerShaperExpression);
                innerShaperExpression = entityShaperNullableMarkingExpressionVisitor!.Visit(innerShaperExpression);

                return innerShaperExpression;
            }
        }

        {
            var result = new Dictionary<ProjectionMember, Expression>(_projectionMapping.Count);

            foreach (var (projectionMember, expression) in _projectionMapping)
            {
                result[projectionMember] = expression switch
                {
                    StructuralTypeProjectionExpression p => AddStructuralTypeProjection(p),
                    JsonQueryExpression p => AddJsonProjection(p),
                    SqlExpression p => Constant(AddToProjection(p, GetProjectionAlias(projectionMember))),
                    _ => throw new UnreachableException("Unexpected expression type in projection mapping.")
                };
            }

            _projectionMapping.Clear();
            _projectionMapping = result;

            return shaperExpression;
        }

        ConstantExpression AddStructuralTypeProjection(StructuralTypeProjectionExpression projection)
        {
            // JSON entity that had some query operations applied on it - it has been converted to a query root via OPENJSON/json_each
            // so it requires different materialization path than regular entity
            // e.g. we need to also add all the child navigations, JSON entity builds all the includes as part of it's own materializer
            // rather than relying on IncludeExpressions in the shaper query
            // also, we don't want to add projection map for synthesized keys, whereas regular entity needs to project every single property it has
            if (projection is { StructuralType: IEntityType entityType }
                && entityType.IsMappedToJson())
            {
                var propertyIndexMap = new Dictionary<IPropertyBase, int>();
                var ownerEntity = entityType;

                do
                {
                    var ownership = ownerEntity.FindOwnership();
                    if (ownership != null)
                    {
                        ownerEntity = ownership.PrincipalEntityType;
                    }
                }
                while (ownerEntity.IsMappedToJson());

                var keyPropertyCount = ownerEntity.FindPrimaryKey()!.Properties.Count;
                foreach (var property in entityType.FindPrimaryKey()!.Properties.Take(keyPropertyCount)
                             .Concat(entityType.GetDeclaredProperties().Where(p => p.GetJsonPropertyName() is not null)))
                {
                    propertyIndexMap[property] = AddToProjection(projection.BindProperty(property), null);
                }

                var childrenProjectionInfo = new List<(JsonProjectionInfo, INavigation)>();
                foreach (var ownedNavigation in entityType.GetNavigations().Where(n => n.TargetEntityType.IsMappedToJson()
                             && n.ForeignKey.IsOwnership
                             && n == n.ForeignKey.PrincipalToDependent))
                {
                    var jsonQueryExpression = (JsonQueryExpression)projection.BindNavigation(ownedNavigation)!.ValueBufferExpression;
                    var jsonProjectionInfo = (JsonProjectionInfo)AddJsonProjection(jsonQueryExpression).Value!;
                    childrenProjectionInfo.Add((jsonProjectionInfo, ownedNavigation));
                }

                return Constant(new QueryableJsonProjectionInfo(propertyIndexMap, childrenProjectionInfo));
            }

            var projections = new Dictionary<IPropertyBase, int>();

            ProcessType(projection);

            void ProcessType(StructuralTypeProjectionExpression typeProjection)
            {
                foreach (var property in typeProjection.StructuralType.GetPropertiesInHierarchy())
                {
                    if (typeProjection is { StructuralType: IEntityType entityType }
                        && entityType.IsMappedToJson()
                        && property.IsOrdinalKeyProperty())
                    {
                        continue;
                    }

                    if (!property.IsAutoLoaded)
                    {
                        continue;
                    }

                    projections[property] = AddToProjection(typeProjection.BindProperty(property), alias: null);
                }

                foreach (var complexProperty in GetAllComplexPropertiesInHierarchy(typeProjection.StructuralType))
                {
                    switch (typeProjection.BindComplexProperty(complexProperty))
                    {
                        case StructuralTypeShaperExpression { ValueBufferExpression: StructuralTypeProjectionExpression nestedProjection }:
                            ProcessType(nestedProjection);
                            break;

                        // Complex (not owned) JSON, single (non-collection)
                        case StructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression jsonQuery }:
                            projections[complexProperty] = ((JsonProjectionInfo)AddJsonProjection(jsonQuery).Value!).JsonColumnIndex;
                            break;

                        // Complex (not owned) JSON, collection
                        case CollectionResultExpression { QueryExpression: JsonQueryExpression jsonQuery }:
                            projections[complexProperty] = ((JsonProjectionInfo)AddJsonProjection(jsonQuery).Value!).JsonColumnIndex;
                            break;

                        default:
                            throw new UnreachableException(
                                "Unexpected complex property binding when building structural type projection.");
                    }
                }
            }

            if (projection.DiscriminatorExpression is not null)
            {
                AddToProjection(projection.DiscriminatorExpression, DiscriminatorColumnAlias);
            }

            return Constant(projections);
        }

        ConstantExpression AddJsonProjection(JsonQueryExpression jsonQueryExpression)
        {
            var jsonScalarExpression = new JsonScalarExpression(
                jsonQueryExpression.JsonColumn,
                jsonQueryExpression.Path,
                jsonQueryExpression.JsonColumn.Type,
                jsonQueryExpression.JsonColumn.TypeMapping!,
                jsonQueryExpression.IsNullable);

            _projection.Add(new ProjectionExpression(jsonScalarExpression, ""));
            var jsonColumnIndex = _projection.Count - 1;
            var keyAccessInfo = new List<(IProperty?, int?, int?)>();

            switch (jsonQueryExpression.StructuralType)
            {
                case IEntityType entityType:
                    var keyProperties = GetMappedKeyProperties(entityType.FindPrimaryKey()!);
                    foreach (var keyProperty in keyProperties)
                    {
                        var keyColumn = jsonQueryExpression.BindProperty(keyProperty);
                        keyAccessInfo.Add((keyProperty, null, AddToProjection(keyColumn)));
                    }

                    foreach (var elementAccessSegment in jsonScalarExpression.Path.Where(x => x.ArrayIndex != null))
                    {
                        if (elementAccessSegment.ArrayIndex is SqlConstantExpression { Value: int intValue })
                        {
                            keyAccessInfo.Add((null, intValue, null));
                        }
                        else
                        {
                            keyAccessInfo.Add((null, null, AddToProjection(elementAccessSegment.ArrayIndex!)));
                        }
                    }

                    break;

                case IComplexType complexType:
                    break;

                default:
                    throw new UnreachableException("Unexpected structural type when building JSON projection.");
            }

            return Constant(new JsonProjectionInfo(jsonColumnIndex, keyAccessInfo, jsonQueryExpression.JsonColumn.Column));
        }

        static IReadOnlyList<IProperty> GetMappedKeyProperties(IKey key)
        {
            if (!key.DeclaringEntityType.IsMappedToJson())
            {
                return key.Properties;
            }

            // TODO: fix this once we enable json entity being owned by another owned non-json entity (issue #28441)

            // for json collections we need to filter out the ordinal key as it's not mapped to any column
            // there could be multiple of these in deeply nested structures,
            // so we traverse to the outermost owner to see how many mapped keys there are
            var currentEntity = key.DeclaringEntityType;
            while (currentEntity.IsMappedToJson())
            {
                currentEntity = currentEntity.FindOwnership()!.PrincipalEntityType;
            }

            var count = currentEntity.FindPrimaryKey()!.Properties.Count;

            return key.Properties.Take(count).ToList();
        }
    }

    /// <summary>
    ///     Replaces current projection mapping with a new one to change what is being projected out from this <see cref="SelectExpression" />.
    /// </summary>
    /// <param name="projectionMapping">A new projection mapping.</param>
    public void ReplaceProjection(IReadOnlyDictionary<ProjectionMember, Expression> projectionMapping)
    {
        _projectionMapping.Clear();

        // A projection is represented either as a projection-member mapping or as a client-projection list, never both
        // (see GetProjection). When switching to a member mapping, any client projections left over from a previous
        // projection (e.g. a prior Select that fell back to index-based binding) must be cleared, otherwise the stale
        // client projections take precedence in ApplyProjection and the member-based shaper fails to remap. See #31209.
        _clientProjections.Clear();
        _aliasForClientProjections.Clear();

        foreach (var (projectionMember, expression) in projectionMapping)
        {
            Check.DebugAssert(
                expression is SqlExpression or StructuralTypeProjectionExpression or JsonQueryExpression,
                "Invalid operation in the projection.");
            _projectionMapping[projectionMember] = expression;
        }
    }

    /// <summary>
    ///     Replaces current projection mapping with a new one to change what is being projected out from this <see cref="SelectExpression" />.
    /// </summary>
    /// <param name="clientProjections">A new projection mapping.</param>
    public void ReplaceProjection(IReadOnlyList<Expression> clientProjections)
    {
        _projectionMapping.Clear();
        _clientProjections.Clear();
        _aliasForClientProjections.Clear();
        foreach (var expression in clientProjections)
        {
            Check.DebugAssert(
                expression is SqlExpression or StructuralTypeProjectionExpression or ShapedQueryExpression or JsonQueryExpression,
                "Invalid operation in the projection.");
            _clientProjections.Add(expression);
            _aliasForClientProjections.Add(null);
        }
    }

    /// <summary>
    ///     Gets the projection mapped to the given <see cref="ProjectionBindingExpression" />.
    /// </summary>
    /// <param name="projectionBindingExpression">A projection binding to search.</param>
    /// <returns>The mapped projection for given projection binding.</returns>
    public Expression GetProjection(ProjectionBindingExpression projectionBindingExpression)
        => projectionBindingExpression.ProjectionMember is { } projectionMember
            ? _projectionMapping[projectionMember]
            : _clientProjections[projectionBindingExpression.Index!.Value];

    /// <summary>
    ///     Adds given <see cref="SqlExpression" /> to the projection.
    /// </summary>
    /// <param name="sqlExpression">An expression to add.</param>
    /// <returns>An int value indicating the index at which the expression was added in the projection list.</returns>
    public int AddToProjection(SqlExpression sqlExpression)
        => AddToProjection(sqlExpression, null);

    private int AddToProjection(SqlExpression sqlExpression, string? alias)
    {
        var existingIndex = _projection.FindIndex(pe => pe.Expression.Equals(sqlExpression));
        if (existingIndex != -1)
        {
            return existingIndex;
        }

        var baseAlias = !string.IsNullOrEmpty(alias)
            ? alias
            : (sqlExpression as ColumnExpression)?.Name;
        if (Alias != null)
        {
            baseAlias ??= "c";
            var counter = 0;

            var currentAlias = baseAlias;
            while (_projection.Any(pe => string.Equals(pe.Alias, currentAlias, StringComparison.OrdinalIgnoreCase)))
            {
                currentAlias = $"{baseAlias}{counter++}";
            }

            baseAlias = currentAlias;
        }

        _projection.Add(new ProjectionExpression(sqlExpression, baseAlias ?? ""));

        return _projection.Count - 1;
    }

    /// <summary>
    ///     Applies filter predicate to the <see cref="SelectExpression" />.
    /// </summary>
    /// <param name="sqlExpression">An expression to use for filtering.</param>
    public void ApplyPredicate(SqlExpression sqlExpression)
    {
        if (sqlExpression is SqlConstantExpression { Value: true })
        {
            return;
        }

        if (Limit != null
            || Offset != null)
        {
            sqlExpression = PushdownIntoSubqueryInternal().Remap(sqlExpression);
        }

        if (_groupBy.Count == 0)
        {
            switch (sqlExpression)
            {
                // If the intersection is empty then we don't remove predicate so that the filter empty out all results.
                case SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Equal,
                    Left: ColumnExpression leftColumn,
                    Right: SqlConstantExpression { Value: string s1 }
                }
                    when TryGetTable(leftColumn, out var table, out _)
                    && table is TpcTablesExpression
                    {
                        DiscriminatorColumn: var discriminatorColumn,
                        DiscriminatorValues: var discriminatorValues
                    } tpcExpression
                    && leftColumn.Equals(discriminatorColumn):
                {
                    var newList = discriminatorValues.Intersect([s1]).ToList();
                    if (newList.Count > 0)
                    {
                        tpcExpression.DiscriminatorValues = newList;
                        return;
                    }

                    break;
                }

                case SqlBinaryExpression
                {
                    OperatorType: ExpressionType.Equal,
                    Left: SqlConstantExpression { Value: string s2 },
                    Right: ColumnExpression rightColumn
                }
                    when TryGetTable(rightColumn, out var table, out _)
                    && table is TpcTablesExpression
                    {
                        DiscriminatorColumn: var discriminatorColumn,
                        DiscriminatorValues: var discriminatorValues
                    } tpcExpression
                    && rightColumn.Equals(discriminatorColumn):
                {
                    var newList = discriminatorValues.Intersect([s2]).ToList();
                    if (newList.Count > 0)
                    {
                        tpcExpression.DiscriminatorValues = newList;
                        return;
                    }

                    break;
                }

                // Identify application of a predicate which narrows the discriminator (e.g. OfType) for TPC, apply it to
                // _tpcDiscriminatorValues (which will be handled later) instead of as a WHERE predicate.
                case InExpression
                {
                    Item: ColumnExpression itemColumn,
                    Values: { } valueExpressions
                }
                    when TryGetTable(itemColumn, out var table, out _)
                    && table is TpcTablesExpression
                    {
                        DiscriminatorColumn: var discriminatorColumn,
                        DiscriminatorValues: var discriminatorValues
                    } tpcExpression
                    && itemColumn.Equals(discriminatorColumn):
                {
                    var constantValues = new string[valueExpressions.Count];
                    for (var i = 0; i < constantValues.Length; i++)
                    {
                        if (valueExpressions[i] is SqlConstantExpression { Value: string value })
                        {
                            constantValues[i] = value;
                        }
                        else
                        {
                            break;
                        }
                    }

                    var newList = discriminatorValues.Intersect(constantValues).ToList();
                    if (newList.Count > 0)
                    {
                        tpcExpression.DiscriminatorValues = newList;
                        return;
                    }

                    break;
                }
            }
        }

        if (_groupBy.Count > 0)
        {
            Having = Having == null
                ? sqlExpression
                : new SqlBinaryExpression(
                    ExpressionType.AndAlso,
                    Having,
                    sqlExpression,
                    typeof(bool),
                    sqlExpression.TypeMapping);
        }
        else
        {
            Predicate = Predicate == null
                ? sqlExpression
                : new SqlBinaryExpression(
                    ExpressionType.AndAlso,
                    Predicate,
                    sqlExpression,
                    typeof(bool),
                    sqlExpression.TypeMapping);
        }
    }

    /// <summary>
    ///     Applies grouping from given key selector.
    /// </summary>
    /// <param name="keySelector">An key selector expression for the GROUP BY.</param>
    public void ApplyGrouping(Expression keySelector)
    {
        ClearOrdering();

        var groupByTerms = new List<SqlExpression>();
        var groupByAliases = new List<string?>();
        PopulateGroupByTerms(keySelector, groupByTerms, groupByAliases, "Key");

        if (groupByTerms.Any(e => e is not ColumnExpression))
        {
            var sqlRemappingVisitor = PushdownIntoSubqueryInternal();
            var newGroupByTerms = new List<SqlExpression>(groupByTerms.Count);
            var subquery = (SelectExpression)_tables[0];
            for (var i = 0; i < groupByTerms.Count; i++)
            {
                var item = groupByTerms[i];
                var newItem = subquery._projection.Any(e => e.Expression.Equals(item))
                    ? sqlRemappingVisitor.Remap(item)
                    : subquery.GenerateOuterColumn(subquery.Alias!, item, groupByAliases[i] ?? "Key");
                newGroupByTerms.Add(newItem);
            }

            new ReplacingExpressionVisitor(groupByTerms, newGroupByTerms).Visit(keySelector);
            groupByTerms = newGroupByTerms;
        }

        _groupBy.AddRange(groupByTerms);

        // Unlike the overload below, doesn't handle an empty identifier. Not used by the query pipeline.
        if (!_identifier.All(e => _groupBy.Contains(e.Column)))
        {
            _identifier.Clear();
            if (_groupBy.All(e => e is ColumnExpression))
            {
                _identifier.AddRange(_groupBy.Select(e => ((ColumnExpression)e, e.TypeMapping!.KeyComparer)));
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Replaces the grouping with grouping sets, each given as the indexes of the current grouping terms it groups by. Returns the
    ///     shaper to translate the rest of the query over, or null if the grouping can't be expressed as grouping sets.
    /// </remarks>
    [EntityFrameworkInternal]
    public RelationalGroupByShaperExpression? ApplyGroupingSets(
        RelationalGroupByShaperExpression groupByShaper,
        IReadOnlyList<IReadOnlyList<int>> sets)
    {
        // A column grouped by under two key members would have to be null for one and not for the other in the same row.
        if (_groupBy.Any(e => e is not ColumnExpression) || _groupBy.Distinct().Count() != _groupBy.Count)
        {
            return null;
        }

        var columns = _groupBy.Cast<ColumnExpression>().ToList();

        _groupBy.Clear();
        _groupBy.Add(
            new GroupingSetsExpression(
                sets.Select(IReadOnlyList<SqlExpression> (s) => s.Select(i => columns[i]).ToList()).ToList()));

        // The same key values can come from several sets, so they no longer identify a row.
        _identifier.Clear();

        // A column left out of a set is null in that set's rows, whatever the column's own nullability.
        return new RelationalGroupByShaperExpression(
            new NullableColumnMakingExpressionVisitor(columns).Visit(groupByShaper.KeySelector),
            groupByShaper.ElementSelector,
            groupByShaper.GroupingEnumerable) { OwningSelectExpression = groupByShaper.OwningSelectExpression };
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     A subquery over the elements of a group correlates on every key column, and so can't find the rows of a set that leaves one
    ///     out. Any other subquery is declined along with it, to stay on the safe side.
    /// </remarks>
    [EntityFrameworkInternal]
    public bool ContainsSubqueryOverGroupingSets()
    {
        var visitor = new SubqueryFindingExpressionVisitor();
        foreach (var expression in _projectionMapping.Values.Concat(_clientProjections))
        {
            visitor.Visit(expression);
        }

        visitor.Visit(Having);

        return visitor.Found;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Once distinct, the projected values identify a row, which the grouping sets themselves couldn't. Only columns can be
    ///     identifiers, so the query is pushed down for them to be that.
    /// </remarks>
    [EntityFrameworkInternal]
    public void ApplyDistinctOverGroupingSets()
    {
        ApplyDistinct();
        PushdownIntoSubquery();

        if (_projectionMapping.Values.All(e => e is ColumnExpression))
        {
            _identifier.AddRange(_projectionMapping.Values.Cast<ColumnExpression>().Select(c => (c, c.TypeMapping!.KeyComparer)));
        }
    }

    private sealed class NullableColumnMakingExpressionVisitor(List<ColumnExpression> columns) : ExpressionVisitor
    {
        protected override Expression VisitExtension(Expression node)
            => node is ColumnExpression column && columns.Contains(column)
                ? column.MakeNullable()
                : base.VisitExtension(node);
    }

    private sealed class SubqueryFindingExpressionVisitor : ExpressionVisitor
    {
        public bool Found { get; private set; }

        protected override Expression VisitExtension(Expression node)
        {
            if (node is SelectExpression or ShapedQueryExpression or GroupingAggregateFallbackExpression)
            {
                Found = true;
                return node;
            }

            return base.VisitExtension(node);
        }
    }

    /// <summary>
    ///     Applies grouping from given key selector and generate <see cref="RelationalGroupByShaperExpression" /> to shape results.
    /// </summary>
    /// <param name="keySelector">An key selector expression for the GROUP BY.</param>
    /// <param name="shaperExpression">The shaper expression for current query.</param>
    /// <param name="sqlExpressionFactory">The sql expression factory to use.</param>
    /// <returns>A <see cref="RelationalGroupByShaperExpression" /> which represents the result of the grouping operation.</returns>
    public RelationalGroupByShaperExpression ApplyGrouping(
        Expression keySelector,
        Expression shaperExpression,
        ISqlExpressionFactory sqlExpressionFactory)
    {
        ClearOrdering();

        var keySelectorToAdd = keySelector;
        var emptyKey = keySelector is NewExpression { Arguments.Count: 0 };
        if (emptyKey)
        {
            keySelectorToAdd = sqlExpressionFactory.ApplyDefaultTypeMapping(sqlExpressionFactory.Constant(1));
        }

        var groupByTerms = new List<SqlExpression>();
        var groupByAliases = new List<string?>();
        PopulateGroupByTerms(keySelectorToAdd, groupByTerms, groupByAliases, "Key");

        if (groupByTerms.Any(e => e is not ColumnExpression))
        {
            // emptyKey will always hit this path.
            var sqlRemappingVisitor = PushdownIntoSubqueryInternal();
            var newGroupByTerms = new List<SqlExpression>(groupByTerms.Count);
            var subquery = (SelectExpression)_tables[0];
            for (var i = 0; i < groupByTerms.Count; i++)
            {
                var item = groupByTerms[i];
                var newItem = subquery._projection.Any(e => e.Expression.Equals(item))
                    ? sqlRemappingVisitor.Remap(item)
                    : subquery.GenerateOuterColumn(subquery.Alias!, item, groupByAliases[i] ?? "Key");
                newGroupByTerms.Add(newItem);
            }

            if (!emptyKey)
            {
                // If non-empty key then we need to regenerate the key selector
                keySelector = new ReplacingExpressionVisitor(groupByTerms, newGroupByTerms).Visit(keySelector);
            }

            groupByTerms = newGroupByTerms;
        }

        _groupBy.AddRange(groupByTerms);

        var clonedSelectExpression = Clone();
        var correlationPredicate = groupByTerms.Zip(clonedSelectExpression._groupBy)
            .Select(e => sqlExpressionFactory.Equal(e.First, e.Second))
            .Aggregate(sqlExpressionFactory.AndAlso);
        clonedSelectExpression._groupBy.Clear();
        clonedSelectExpression.ApplyPredicate(correlationPredicate);

        // A SelectExpression without an identifier (e.g. a keyless entity type) vacuously has every identifier column in the grouping
        // terms, but it still needs the grouping terms to tell its groups apart, so it is treated like one whose identifier isn't.
        if (_identifier.Count == 0 || !_identifier.All(e => _groupBy.Contains(e.Column)))
        {
            _preGroupByIdentifier = _identifier.ToList();
            _identifier.Clear();
            if (_groupBy.All(e => e is ColumnExpression))
            {
                _identifier.AddRange(_groupBy.Select(e => ((ColumnExpression)e, e.TypeMapping!.KeyComparer)));
            }
        }

        // #22517/#30915: the per-group correlated subquery shaper is bound against clonedSelectExpression, not
        // against this SelectExpression, so any non-entity nullability marker recorded here must be carried over
        // onto the clone; RemapGroupingElementShaper rebuilds the shaper and owns that transfer.
        var rebuiltShaperExpression = RemapGroupingElementShaper(clonedSelectExpression, shaperExpression);

        return new RelationalGroupByShaperExpression(
            keySelector,
            shaperExpression,
            new ShapedQueryExpression(clonedSelectExpression, rebuiltShaperExpression)) { OwningSelectExpression = this };
    }

    // A collection's rows are told apart on the client by their identifier values. The database told them apart by their provider
    // values, so a converted identifier is read and compared as one, rather than through its converter, which can turn the same
    // database value into instances the model type's comparer doesn't consider equal - every row would then look like the start of a
    // new collection, and the shaper would never move past it - or into different values altogether, as a write converter that isn't
    // deterministic does. A final GroupBy's key isn't one of these: see its GetIdentifierAccessor.
    private static (Expression Accessor, ValueComparer Comparer) CreateIdentifierAccessor(
        ProjectionBindingExpression projectionBinding,
        SqlExpression column,
        ValueComparer comparer)
        => column.TypeMapping is { Converter: not null } typeMapping
            ? (new ProviderValueProjectionBindingExpression(projectionBinding, typeMapping), typeMapping.ProviderValueComparer)
            : (projectionBinding, comparer);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Keeps the first row of each group in place of the grouping. Rows are numbered with
    ///     ROW_NUMBER() OVER(PARTITION BY &lt;grouping terms&gt; ORDER BY &lt;orderings&gt;) and filtered to 1, as AddJoin does for a group's element.
    ///     `projection` is an expression over the grouping terms (e.g. the key selector), returned remapped to the new columns.
    /// </remarks>
    [EntityFrameworkInternal]
    public Expression ApplyFirstRowPerGroup(
        Expression projection,
        IReadOnlyList<OrderingExpression> orderings,
        ISqlExpressionFactory sqlExpressionFactory)
    {
        Check.DebugAssert(_groupBy.Count > 0, "The selectExpression doesn't have grouping terms.");
        Check.DebugAssert(
            Limit == null && Offset == null && !IsDistinct && Having == null,
            "Grouped SelectExpression has state over the groups.");

        var partitions = _groupBy.ToList();
        _groupBy.Clear();

        // Restore the identifier from before the grouping, as ApplyProjection does for a final GroupBy.
        if (_preGroupByIdentifier is not null)
        {
            _identifier.Clear();
            _identifier.AddRange(_preGroupByIdentifier);
            _preGroupByIdentifier = null;
        }

        var one = sqlExpressionFactory.ApplyDefaultTypeMapping(sqlExpressionFactory.Constant(1));
        var rowNumberExpression = new RowNumberExpression(partitions, GetRowNumberOrderings(orderings, _identifier), one.TypeMapping);
        var sqlRemappingVisitor = PushdownIntoSubqueryInternal();
        var subquery = (SelectExpression)_tables[0];
        var rowNumberColumn = subquery.GenerateOuterColumn(subquery.Alias!, rowNumberExpression, "row");
        ApplyPredicate(sqlExpressionFactory.LessThanOrEqual(rowNumberColumn, one));

        return sqlRemappingVisitor.Visit(projection);
    }

    // ROW_NUMBER() needs an ordering. Without one, number by the identifier, or in no particular order.
    private static List<OrderingExpression> GetRowNumberOrderings(
        IReadOnlyList<OrderingExpression> orderings,
        IReadOnlyList<(ColumnExpression Column, ValueComparer Comparer)> identifier)
        => orderings.Count > 0
            ? orderings.ToList()
            : identifier.Count > 0
                ? identifier.Select(e => new OrderingExpression(e.Column, true)).ToList()
                : [new OrderingExpression(new SqlFragmentExpression("(SELECT 1)", typeof(int)), true)];

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Identifies the groups of a final GroupBy by the given value, computed by the database, rather than by comparing the grouping
    ///     terms on the client.
    /// </remarks>
    /// <param name="groupIdentifier">A value which is equal for rows of the same group, and differs between consecutive groups.</param>
    [EntityFrameworkInternal]
    public void ApplyGroupIdentifier(SqlExpression groupIdentifier)
    {
        Check.DebugAssert(_groupBy.Count > 0, "The selectExpression doesn't have grouping terms.");

        _groupIdentifier = groupIdentifier;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public void AddToIdentifier(ColumnExpression column, ValueComparer comparer)
    {
        Check.DebugAssert(_identifier.Count > 0, "Only a key-based identifier can be extended.");

        _identifier.Add((column, comparer));
    }

    private static void PopulateGroupByTerms(
        Expression keySelector,
        List<SqlExpression> groupByTerms,
        List<string?> groupByAliases,
        string? name)
    {
        switch (keySelector)
        {
            case SqlExpression sqlExpression:
                groupByTerms.Add(sqlExpression);
                groupByAliases.Add(name);
                break;

            case NewExpression newExpression:
                for (var i = 0; i < newExpression.Arguments.Count; i++)
                {
                    PopulateGroupByTerms(newExpression.Arguments[i], groupByTerms, groupByAliases, newExpression.Members?[i].Name);
                }

                break;

            case MemberInitExpression memberInitExpression:
                PopulateGroupByTerms(memberInitExpression.NewExpression, groupByTerms, groupByAliases, null);
                foreach (var argument in memberInitExpression.Bindings)
                {
                    var memberAssignment = (MemberAssignment)argument;
                    PopulateGroupByTerms(memberAssignment.Expression, groupByTerms, groupByAliases, memberAssignment.Member.Name);
                }

                break;

            case UnaryExpression { NodeType: ExpressionType.Convert or ExpressionType.ConvertChecked } unaryExpression:
                PopulateGroupByTerms(unaryExpression.Operand, groupByTerms, groupByAliases, name);
                break;

            case StructuralTypeShaperExpression { ValueBufferExpression: StructuralTypeProjectionExpression projection }:
                foreach (var property in projection.StructuralType.GetPropertiesInHierarchy())
                {
                    PopulateGroupByTerms(projection.BindProperty(property), groupByTerms, groupByAliases, name: null);
                }

                if (projection.DiscriminatorExpression != null)
                {
                    PopulateGroupByTerms(
                        projection.DiscriminatorExpression, groupByTerms, groupByAliases, name: DiscriminatorColumnAlias);
                }

                foreach (var complexProperty in projection.StructuralType.GetComplexProperties())
                {
                    PopulateGroupByTerms(projection.BindComplexProperty(complexProperty), groupByTerms, groupByAliases, name: null);
                }

                break;

            default:
                throw new InvalidOperationException(RelationalStrings.InvalidKeySelectorForGroupBy(keySelector, keySelector.GetType()));
        }
    }

    /// <summary>
    ///     Applies ordering to the <see cref="SelectExpression" />. This overwrites any previous ordering specified.
    /// </summary>
    /// <param name="orderingExpression">An ordering expression to use for ordering.</param>
    public void ApplyOrdering(OrderingExpression orderingExpression)
    {
        if (Limit is SqlConstantExpression { Value: 1 })
        {
            return;
        }

        if (IsDistinct
            || Limit != null
            || Offset != null)
        {
            orderingExpression = orderingExpression.Update(PushdownIntoSubqueryInternal().Remap(orderingExpression.Expression));
        }

        _orderings.Clear();
        AppendOrdering(orderingExpression);
    }

    /// <summary>
    ///     Appends ordering to the existing orderings of the <see cref="SelectExpression" />.
    /// </summary>
    /// <param name="orderingExpression">An ordering expression to use for ordering.</param>
    public void AppendOrdering(OrderingExpression orderingExpression)
    {
        if (Limit is SqlConstantExpression { Value: 1 })
        {
            return;
        }

        AppendOrderingInternal(orderingExpression);
    }

    private void AppendOrderingInternal(OrderingExpression orderingExpression)
    {
        if (!_orderings.Any(o => o.Expression.Equals(orderingExpression.Expression)))
        {
            _orderings.Add(orderingExpression);
        }
    }

    private void AppendIdentifierOrderingToPagedSubquery(ColumnExpression identifierColumn)
    {
        if (TryGetTable(identifierColumn, out var table, out _)
            && table.UnwrapJoin() is SelectExpression subquery
            && (subquery.Limit != null || subquery.Offset != null)
            && subquery._projection.FirstOrDefault(p => p.Alias == identifierColumn.Name) is { } projection)
        {
            subquery.AppendOrderingInternal(new OrderingExpression(projection.Expression, ascending: true));

            if (projection.Expression is ColumnExpression innerColumn)
            {
                subquery.AppendIdentifierOrderingToPagedSubquery(innerColumn);
            }
        }
    }

    /// <summary>
    ///     Reverses the existing orderings on the <see cref="SelectExpression" />.
    /// </summary>
    public void ReverseOrderings()
    {
        if (Limit != null
            || Offset != null)
        {
            PushdownIntoSubquery();
        }

        var existingOrderings = _orderings.ToArray();

        _orderings.Clear();

        foreach (var existingOrdering in existingOrderings)
        {
            _orderings.Add(new OrderingExpression(existingOrdering.Expression, !existingOrdering.IsAscending));
        }
    }

    /// <summary>
    ///     Clears existing orderings.
    /// </summary>
    public void ClearOrdering()
        => _orderings.Clear();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public void TryApplyExtremalKeyLookup(ISqlExpressionFactory sqlExpressionFactory, SqlExpression limit)
    {
        if (this is
            {
                IsDistinct: false, Limit: null, Offset: null, GroupBy: [], Having: null,
                Tables: [TableExpression { Table: ITable } table],
                Orderings: [
                    { IsAscending: true, Expression: SqlBinaryExpression
                        { OperatorType: ExpressionType.Equal, Left: ColumnExpression key, Right: SqlConstantExpression { Value: null } } },
                    var keyOrdering, ..]
            }
            && key.Equals(keyOrdering.Expression)
            && IsStoredColumn(key, table)
            && IsRepeatable(Predicate, table)
            && Orderings.Skip(2).All(o => IsStoredColumn(o.Expression, table)))
        {
            // The scalar lookup ignores null keys. If all are null, select the first null in source order.
            // Only repeat a filtered base table; paging, volatile expressions and joins must retain a single source.
            var extremal = Clone();
            var innerOrdering = extremal.Orderings[1];
            extremal.ApplyPredicate(sqlExpressionFactory.IsNotNull(innerOrdering.Expression));
            extremal.ApplyOrdering(innerOrdering);
            extremal.ReplaceProjection([innerOrdering.Expression]);
            extremal.ApplyLimit(limit);
            extremal.ApplyProjection();
            var scalar = new ScalarSubqueryExpression(extremal);
            // INTERSECT compares singleton keys with nulls equal, including under relational null semantics.
            var left = new SelectExpression(key, _sqlAliasManager);
            var right = new SelectExpression(scalar, _sqlAliasManager);
            left.ApplyIntersect(right, distinct: true);
            left.ApplyProjection();
            ApplyPredicate(sqlExpressionFactory.Exists(left));
            _orderings.RemoveRange(0, 2);
        }
    }

    private static bool IsStoredColumn(SqlExpression expression, TableExpression table)
        => expression is ColumnExpression { Column: IColumn { ComputedColumnSql: null } column } c
            && c.TableAlias == table.Alias && column.Table == table.Table;

    private static bool IsRepeatable(SqlExpression? expression, TableExpression table)
        => expression switch
        {
            null or SqlConstantExpression or SqlParameterExpression => true,
            ColumnExpression => IsStoredColumn(expression, table),
            SqlUnaryExpression { OperatorType: ExpressionType.Equal or ExpressionType.NotEqual } unary
                => IsRepeatable(unary.Operand, table),
            SqlBinaryExpression { OperatorType: ExpressionType.AndAlso or ExpressionType.OrElse or ExpressionType.Equal
                or ExpressionType.NotEqual or ExpressionType.GreaterThan or ExpressionType.LessThan
                or ExpressionType.GreaterThanOrEqual or ExpressionType.LessThanOrEqual } binary
                => IsRepeatable(binary.Left, table) && IsRepeatable(binary.Right, table),
            _ => false
        };

    /// <summary>
    ///     Applies limit to the <see cref="SelectExpression" /> to limit the number of rows returned in the result set.
    /// </summary>
    /// <param name="sqlExpression">An expression representing limit row count.</param>
    public void ApplyLimit(SqlExpression sqlExpression)
    {
        if (Limit != null)
        {
            PushdownIntoSubquery();
        }

        SetLimit(sqlExpression);
    }

    /// <summary>
    ///     Sets a new limit of the <see cref="SelectExpression" /> to limit the number of rows returned in the result set.
    /// </summary>
    /// <param name="sqlExpression">An expression representing limit row count.</param>
    [EntityFrameworkInternal]
    public void SetLimit(SqlExpression sqlExpression)
    {
        Limit = sqlExpression;

        if (Offset is null && Limit is SqlConstantExpression { Value: 1 })
        {
            IsDistinct = false;
        }
    }

    /// <summary>
    ///     Applies offset to the <see cref="SelectExpression" /> to skip the number of rows in the result set.
    /// </summary>
    /// <param name="sqlExpression">An expression representing offset row count.</param>
    public void ApplyOffset(SqlExpression sqlExpression)
    {
        if (Limit != null
            || Offset != null
            || (IsDistinct && Orderings.Count == 0))
        {
            PushdownIntoSubquery();
        }

        Offset = sqlExpression;
    }

    private enum SetOperationType
    {
        Except,
        Intersect,
        Union
    }

    /// <summary>
    ///     Applies EXCEPT operation to the <see cref="SelectExpression" />.
    /// </summary>
    /// <param name="source2">A <see cref="SelectExpression" /> to perform the operation.</param>
    /// <param name="distinct">A bool value indicating if resulting table source should remove duplicates.</param>
    public void ApplyExcept(SelectExpression source2, bool distinct)
        => ApplySetOperation(SetOperationType.Except, source2, distinct);

    /// <summary>
    ///     Applies INTERSECT operation to the <see cref="SelectExpression" />.
    /// </summary>
    /// <param name="source2">A <see cref="SelectExpression" /> to perform the operation.</param>
    /// <param name="distinct">A bool value indicating if resulting table source should remove duplicates.</param>
    public void ApplyIntersect(SelectExpression source2, bool distinct)
        => ApplySetOperation(SetOperationType.Intersect, source2, distinct);

    /// <summary>
    ///     Applies UNION operation to the <see cref="SelectExpression" />.
    /// </summary>
    /// <param name="source2">A <see cref="SelectExpression" /> to perform the operation.</param>
    /// <param name="distinct">A bool value indicating if resulting table source should remove duplicates.</param>
    public void ApplyUnion(SelectExpression source2, bool distinct)
        => ApplySetOperation(SetOperationType.Union, source2, distinct);

    private void ApplySetOperation(
        SetOperationType setOperationType,
        SelectExpression select2,
        bool distinct)
    {
        var select1 = new SelectExpression(
            alias: null, tables: _tables.ToList(), groupBy: _groupBy.ToList(), projections: [], orderings: _orderings.ToList(),
            annotations: Annotations, sqlAliasManager: _sqlAliasManager)
        {
            IsDistinct = IsDistinct,
            Predicate = Predicate,
            Having = Having,
            Offset = Offset,
            Limit = Limit,
        };
        Offset = null;
        Limit = null;
        IsDistinct = false;
        Predicate = null;
        Having = null;
        _groupBy.Clear();
        _orderings.Clear();
        _tables.Clear();
        select1._projectionMapping = [with(_projectionMapping)];
        _projectionMapping.Clear();
        select1._identifier.AddRange(_identifier);
        _identifier.Clear();

        var outerIdentifiers = select1._identifier.Count == select2._identifier.Count
            ? new ColumnExpression?[select1._identifier.Count]
            : [];
        // A distinct set operation's result is uniquely identified by all its projected columns, so they can serve as the identifier
        // even when the identifiers of the two sides can't be matched (e.g. they have different counts).
        var canIdentifyByProjection = distinct && select1._identifier.Count > 0 && select2._identifier.Count > 0;
        var entityProjectionIdentifiers = new List<ColumnExpression>();
        var entityProjectionValueComparers = new List<ValueComparer>();
        var otherExpressions = new List<(SqlExpression Expression, ValueComparer Comparer)>();

        // Push down into a subquery if limit/offset are defined. If not, any orderings can be discarded as set operations don't preserve
        // them.
        // Note that in some databases it may be possible to preserve the internal ordering of the set operands for Concat, but we don't
        // currently support that.
        if (select1.Limit != null || select1.Offset != null)
        {
            select1.PushdownIntoSubqueryInternal(liftOrderings: false);
        }
        else
        {
            select1.ClearOrdering();
        }

        // Do the same for the other side of the set operation
        if (select2.Limit != null || select2.Offset != null)
        {
            select2.PushdownIntoSubqueryInternal(liftOrderings: false);
        }
        else
        {
            select2.ClearOrdering();
        }

        if (distinct)
        {
            select1.IsDistinct = false;
            select2.IsDistinct = false;
        }

        if (_clientProjections.Count > 0
            || select2._clientProjections.Count > 0)
        {
            throw new InvalidOperationException(RelationalStrings.SetOperationsNotAllowedAfterClientEvaluation);
        }

        if (select1._projectionMapping.Count != select2._projectionMapping.Count)
        {
            // For DTO each side can have different projection mapping if some columns are not present.
            // We need to project null for missing columns.
            throw new InvalidOperationException(RelationalStrings.ProjectionMappingCountMismatch);
        }

        var setOperationAlias = _sqlAliasManager.GenerateTableAlias(setOperationType.ToString());

        foreach (var (projectionMember, expression1, expression2) in select1._projectionMapping.Join(
                     select2._projectionMapping,
                     kv => kv.Key,
                     kv => kv.Key,
                     (kv1, kv2) => (kv1.Key, Value1: kv1.Value, Value2: kv2.Value)))
        {
            if (expression1 is StructuralTypeProjectionExpression projection1
                && expression2 is StructuralTypeProjectionExpression projection2)
            {
                HandleStructuralTypeProjection(projectionMember, select1, projection1, select2, projection2);
                continue;
            }

            var innerColumn1 = (SqlExpression)expression1;
            var innerColumn2 = (SqlExpression)expression2;

            var projectionAlias = GenerateUniqueColumnAlias(
                GetProjectionAlias(projectionMember)
                ?? (innerColumn1 as ColumnExpression)?.Name
                ?? "c");

            var innerProjection1 = new ProjectionExpression(innerColumn1, projectionAlias);
            var innerProjection2 = new ProjectionExpression(innerColumn2, projectionAlias);
            select1._projection.Add(innerProjection1);
            select2._projection.Add(innerProjection2);
            var outerProjection = CreateColumnExpression(innerProjection1, setOperationAlias);

            // The first source may not have a type mapping yet, e.g. an inline or parameter collection (VALUES, OPENJSON...), whose
            // type mapping gets inferred from the other source later. Take the type mapping from the other source in that case.
            if (outerProjection.TypeMapping is null
                && innerProjection2.Expression.TypeMapping is { } typeMapping2)
            {
                outerProjection = (ColumnExpression)outerProjection.ApplyTypeMapping(typeMapping2);
            }

            if (IsNullableProjection(innerProjection1)
                || IsNullableProjection(innerProjection2))
            {
                outerProjection = outerProjection.MakeNullable();
            }

            _projectionMapping[projectionMember] = outerProjection;

            if (outerIdentifiers.Length > 0)
            {
                // If we happen to project identifier columns, make them candidates for lifting up to be the outer identifiers for the
                // set operation result. Note that we check below that *all* identifier columns are projected out, since a partial
                // identifier (e.g. one column in a composite key) is insufficient.
                var index = select1._identifier.FindIndex(e => e.Column.Equals(expression1));
                if (index != -1)
                {
                    if (select2._identifier[index].Column.Equals(expression2))
                    {
                        outerIdentifiers[index] = outerProjection;
                    }
                    else
                    {
                        // If select1 matched but select2 did not then we erase all identifiers
                        // TODO: We could make this little more robust by allow the indexes to be different. See issue#24475
                        // i.e. Identifier ordering being different.
                        outerIdentifiers = [];
                    }
                }
            }

            if (outerIdentifiers.Length > 0 || canIdentifyByProjection)
            {
                // we need comparer (that we get from type mapping) for identifiers
                // it may happen that one side of the set operation comes from collection parameter
                // and therefore doesn't have type mapping (yet - we infer those after the translation is complete)
                // but for set operation at least one side should have type mapping, otherwise whole thing would have been parameterized out
                // this can only happen in compiled query, since we always parameterize parameters there - if this happens we throw
                var outerTypeMapping = innerProjection1.Expression.TypeMapping ?? innerProjection2.Expression.TypeMapping;
                if (outerTypeMapping == null)
                {
                    throw new InvalidOperationException(
                        RelationalStrings.SetOperationsRequireAtLeastOneSideWithValidTypeMapping(setOperationType));
                }

                otherExpressions.Add((outerProjection, outerTypeMapping.KeyComparer));
            }
        }

        // We generate actual set operation after applying projection to lift group by aggregate
        var setExpression = setOperationType switch
        {
            SetOperationType.Except => (SetOperationBase)new ExceptExpression(setOperationAlias, select1, select2, distinct),
            SetOperationType.Intersect => new IntersectExpression(setOperationAlias, select1, select2, distinct),
            SetOperationType.Union => new UnionExpression(setOperationAlias, select1, select2, distinct),
            _ => throw new InvalidOperationException(CoreStrings.InvalidSwitch(nameof(setOperationType), setOperationType))
        };
        _tables.Add(setExpression);

        select1._projectionMapping.Clear();
        select2._projectionMapping.Clear();

        // Mark both inner subqueries as immutable
        select1.IsMutable = false;
        select2.IsMutable = false;

        // We should apply _identifiers only when it is distinct and actual select expression had identifiers.
        if (canIdentifyByProjection)
        {
            // If we find matching identifier in outer level then we just use them.
            if (outerIdentifiers.Length > 0 && outerIdentifiers.All(e => e != null))
            {
                _identifier.AddRange(outerIdentifiers.Zip(select1._identifier, (c, i) => (c!, i.Comparer)));
            }
            else
            {
                _identifier.Clear();
                if (otherExpressions.Count == 0)
                {
                    // If there are no other expressions then we can use all entityProjectionIdentifiers
                    _identifier.AddRange(entityProjectionIdentifiers.Zip(entityProjectionValueComparers));
                }
                else if (otherExpressions.All(e => e.Expression is ColumnExpression))
                {
                    _identifier.AddRange(entityProjectionIdentifiers.Zip(entityProjectionValueComparers));
                    _identifier.AddRange(otherExpressions.Select(e => ((ColumnExpression)e.Expression, e.Comparer)));
                }
            }
        }

        void HandleStructuralTypeProjection(
            ProjectionMember projectionMember,
            SelectExpression select1,
            StructuralTypeProjectionExpression projection1,
            SelectExpression select2,
            StructuralTypeProjectionExpression projection2)
        {
            if (projection1.StructuralType != projection2.StructuralType)
            {
                throw new InvalidOperationException(
                    RelationalStrings.SetOperationOverDifferentStructuralTypes(
                        projection1.StructuralType.DisplayName(), projection2.StructuralType.DisplayName()));
            }

            var resultProjection = ProcessStructuralType(projection1, projection2);
            _projectionMapping[projectionMember] = resultProjection;

            StructuralTypeProjectionExpression ProcessStructuralType(
                StructuralTypeProjectionExpression structuralProjection1,
                StructuralTypeProjectionExpression structuralProjection2)
            {
                var propertyExpressions = new Dictionary<IProperty, ColumnExpression>();
                var complexPropertyCache = new Dictionary<IComplexProperty, Expression>();
                var type = structuralProjection1.StructuralType;

                foreach (var property in type.GetPropertiesInHierarchy())
                {
                    var column1 = structuralProjection1.BindProperty(property);
                    var column2 = structuralProjection2.BindProperty(property);
                    var alias = GenerateUniqueColumnAlias(column1.Name);
                    var innerProjection = new ProjectionExpression(column1, alias);
                    select1._projection.Add(innerProjection);
                    select2._projection.Add(new ProjectionExpression(column2, alias));
                    var outerColumn = CreateColumnExpression(innerProjection, setOperationAlias);
                    if (column1.IsNullable
                        || column2.IsNullable)
                    {
                        outerColumn = outerColumn.MakeNullable();
                    }

                    propertyExpressions[property] = outerColumn;

                    // Lift up any identifier columns to the set operation result (the outer).
                    // This is typically the entity primary key columns, but can also be all of a complex type's properties if Distinct
                    // was previously called.
                    if (outerIdentifiers.Length > 0)
                    {
                        var index = select1._identifier.FindIndex(e => e.Column.Equals(column1));
                        if (index != -1)
                        {
                            if (select2._identifier[index].Column.Equals(column2))
                            {
                                outerIdentifiers[index] = outerColumn;
                            }
                            else
                            {
                                // If select1 matched but select2 did not then we erase all identifiers
                                // TODO: We could make this little more robust by allow the indexes to be different. See issue#24475
                                // i.e. Identifier ordering being different.
                                outerIdentifiers = [];
                            }
                        }
                    }

                    // If the top-level projection - not the current nested one - is a complex type and not an entity type, then add
                    // all its columns to the "otherExpressions" list (i.e. columns not part of a an entity primary key). This is
                    // the same as with a non-structural type projection. Identifier columns are included too, since this list is
                    // only used when the outer identifiers couldn't all be matched.
                    if ((outerIdentifiers.Length > 0 || canIdentifyByProjection)
                        && projection1.StructuralType is IComplexType)
                    {
                        var outerTypeMapping = column1.TypeMapping ?? column2.TypeMapping;
                        if (outerTypeMapping == null)
                        {
                            throw new InvalidOperationException(
                                RelationalStrings.SetOperationsRequireAtLeastOneSideWithValidTypeMapping(setOperationType));
                        }

                        otherExpressions.Add((outerColumn, outerTypeMapping.KeyComparer));
                    }
                }

                foreach (var complexProperty in GetAllComplexPropertiesInHierarchy(type))
                {
                    var complexPropertyShaper1 = structuralProjection1.BindComplexProperty(complexProperty);
                    var complexPropertyShaper2 = structuralProjection2.BindComplexProperty(complexProperty);

                    switch ((complexPropertyShaper1, complexPropertyShaper2))
                    {
                        // Set operation over type that contains a structural type mapped to table splitting -
                        // recurse to continue processing all the properties of the structural type
                        case
                            (
                            StructuralTypeShaperExpression { ValueBufferExpression: StructuralTypeProjectionExpression projection1 },
                            StructuralTypeShaperExpression { ValueBufferExpression: StructuralTypeProjectionExpression projection2 }
                            ):
                            var resultComplexProjection = ProcessStructuralType(projection1, projection2);

                            var outerShaper = new RelationalStructuralTypeShaperExpression(
                                complexProperty.ComplexType,
                                resultComplexProjection,
                                resultComplexProjection.IsNullable);

                            complexPropertyCache[complexProperty] = outerShaper;
                            break;

                        // Set operation over type that contains a JSON-mapped complex type (non-collection)
                        case
                            (
                            StructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression jsonQuery1 } shaper1,
                            StructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression jsonQuery2 } shaper2
                            ):
                            var outerJsonQuery = ProcessJson(jsonQuery1, jsonQuery2);
                            complexPropertyCache[complexProperty] = new RelationalStructuralTypeShaperExpression(
                                complexProperty.ComplexType, outerJsonQuery, shaper1.IsNullable || shaper2.IsNullable);
                            continue;

                        // Set operation over type that contains a JSON-mapped complex type (collection)
                        case
                            (
                            CollectionResultExpression { QueryExpression: JsonQueryExpression jsonQuery1 } collection1,
                            CollectionResultExpression { QueryExpression: JsonQueryExpression jsonQuery2 } collection2
                            ):
                            complexPropertyCache[complexProperty] = new CollectionResultExpression(
                                ProcessJson(jsonQuery1, jsonQuery2), complexProperty, complexProperty.ComplexType.ClrType);
                            continue;

                        default:
                            throw new UnreachableException(
                                "Unexpected complex property binding in set operation over structural types.");
                    }

                    JsonQueryExpression ProcessJson(JsonQueryExpression jsonQuery1, JsonQueryExpression jsonQuery2)
                    {
                        Check.DebugAssert(jsonQuery1.StructuralType == jsonQuery2.StructuralType);
                        Check.DebugAssert(jsonQuery1.Type == jsonQuery2.Type);

                        // Convert the JsonQueryExpression to a JsonScalarExpression, which is our current representation for a complex
                        // JSON in the SQL tree (as opposed to in the shaper) - see #36392.
                        var jsonScalar1 = new JsonScalarExpression(
                            jsonQuery1.JsonColumn,
                            jsonQuery1.Path,
                            jsonQuery1.Type,
                            jsonQuery1.JsonColumn.TypeMapping,
                            jsonQuery1.IsNullable);
                        var jsonScalar2 = new JsonScalarExpression(
                            jsonQuery2.JsonColumn,
                            jsonQuery2.Path,
                            jsonQuery2.Type,
                            jsonQuery2.JsonColumn.TypeMapping,
                            jsonQuery2.IsNullable);

                        var alias = GenerateUniqueColumnAlias(complexProperty.Name);
                        var innerProjection = new ProjectionExpression(jsonScalar1, alias);
                        select1._projection.Add(innerProjection);
                        select2._projection.Add(new ProjectionExpression(jsonScalar2, alias));

                        // The JsonColumn always represents the containing JSON column, so flow its model column through the set
                        // operation even though the projection itself is a JsonScalarExpression (which has no model column of its own).
                        var outerColumn = CreateColumnExpression(innerProjection, setOperationAlias, jsonQuery1.JsonColumn.Column);
                        if (jsonScalar1.IsNullable || jsonScalar2.IsNullable)
                        {
                            outerColumn = outerColumn.MakeNullable();
                        }

                        return new JsonQueryExpression(
                            jsonQuery1.StructuralType,
                            outerColumn,
                            keyPropertyMap: null, // For owned entities only, here we're processing a complex type
                            jsonQuery1.Path,
                            jsonQuery1.Type,
                            collection: jsonQuery1.IsCollection,
                            jsonQuery1.IsNullable || jsonQuery2.IsNullable);
                    }
                }

                var discriminatorExpression = structuralProjection1.DiscriminatorExpression;
                if (structuralProjection1.DiscriminatorExpression != null
                    && structuralProjection2.DiscriminatorExpression != null)
                {
                    var alias = GenerateUniqueColumnAlias(DiscriminatorColumnAlias);
                    var innerProjection = new ProjectionExpression(structuralProjection1.DiscriminatorExpression, alias);
                    select1._projection.Add(innerProjection);
                    select2._projection.Add(new ProjectionExpression(structuralProjection2.DiscriminatorExpression, alias));
                    discriminatorExpression = CreateColumnExpression(innerProjection, setOperationAlias);
                }

                var outerProjection = new StructuralTypeProjectionExpression(
                    type, propertyExpressions, complexPropertyCache, nullable: false, discriminatorExpression,
                    structuralProjection1.TableMap);

                if (canIdentifyByProjection && outerProjection is { StructuralType: IEntityType entityType })
                {
                    var primaryKey = entityType.FindPrimaryKey();

                    // We know that there are existing identifiers (see condition above); we know we must have a key since a keyless
                    // entity type would have wiped the identifiers when generating the join.
                    Check.DebugAssert(primaryKey != null, "primary key is null.");
                    foreach (var property in primaryKey.Properties)
                    {
                        entityProjectionIdentifiers.Add(outerProjection.BindKeyProperty(property));
                        entityProjectionValueComparers.Add(property.GetKeyValueComparer());
                    }
                }

                return outerProjection;
            }
        }

        string GenerateUniqueColumnAlias(string baseAlias)
        {
            var currentAlias = baseAlias;
            var counter = 0;
            while (select1._projection.Any(pe => string.Equals(pe.Alias, currentAlias, StringComparison.OrdinalIgnoreCase)))
            {
                currentAlias = $"{baseAlias}{counter++}";
            }

            return currentAlias;
        }
    }

    private static bool IsNullableProjection(ProjectionExpression projectionExpression)
        => projectionExpression.Expression switch
        {
            ColumnExpression columnExpression => columnExpression.IsNullable,
            SqlConstantExpression sqlConstantExpression => sqlConstantExpression.Value == null,
            _ => true
        };

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public void ApplyDefaultIfEmpty(ISqlExpressionFactory sqlExpressionFactory, bool shaperNullable)
    {
        var nullSqlExpression = sqlExpressionFactory.ApplyDefaultTypeMapping(
            new SqlConstantExpression(null, typeof(string), null));

        var dummySelectExpression = CreateImmutable(
            _sqlAliasManager.GenerateTableAlias("empty"),
            tables: [],
            [new ProjectionExpression(nullSqlExpression, "empty")],
            _sqlAliasManager);

        if (Orderings.Any()
            || Limit != null
            || Offset != null
            || IsDistinct
            || Predicate != null
            || Tables.Count > 1
            || GroupBy.Count > 0)
        {
            PushdownIntoSubquery();
        }

        var joinPredicate = sqlExpressionFactory.Equal(sqlExpressionFactory.Constant(1), sqlExpressionFactory.Constant(1));
        var joinTable = new LeftJoinExpression(Tables.Single(), joinPredicate);
        _tables.Clear();
        _tables.Add(dummySelectExpression);
        _tables.Add(joinTable);

        MakeProjectionNullable(sqlExpressionFactory, shaperNullable);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public void MakeProjectionNullable(ISqlExpressionFactory sqlExpressionFactory, bool shaperNullable)
    {
        // Go over all projected columns and make them nullable; for non-nullable value types, add a SQL COALESCE as well.

        var projectionMapping = new Dictionary<ProjectionMember, Expression>();
        foreach (var (projectionMember, projection) in _projectionMapping)
        {
            var newProjection = projection switch
            {
                StructuralTypeProjectionExpression p => p.MakeNullable(),
                ColumnExpression column => column.MakeNullable(),
                var p => p
            };

            // The DefaultIfEmpty translation integrates the original source query as a LEFT JOIN, causing null to be returned when no
            // rows matched (the default case). If the projected type is nullable that's perfect as-is, but if it's a non-nullable value
            // type, we need to apply a COALESCE to get the CLR default instead.
            // Note that the projections observed above in _projectionMapping don't contain accurate nullability information,
            // since SQL expressions get Nullable<T> stripped out. So we instead flow the shaper nullability into here.
            if (newProjection is SqlExpression { Type: var type } newSqlProjection && !shaperNullable)
            {
                newProjection = sqlExpressionFactory.Coalesce(
                    newSqlProjection,
                    sqlExpressionFactory.Constant(type.GetDefaultValue(), type));
            }

            projectionMapping[projectionMember] = newProjection;
        }

        // ChildIdentifiers shouldn't be required to be updated since during translation they should be empty.
        for (var i = 0; i < _identifier.Count; i++)
        {
            if (_identifier[i].Column is { } column)
            {
                _identifier[i] = (column.MakeNullable(), _identifier[i].Comparer);
            }
        }

        _projectionMapping = projectionMapping;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public StructuralTypeShaperExpression? GenerateOwnedReferenceEntityProjectionExpression(
        StructuralTypeProjectionExpression principalEntityProjection,
        INavigation navigation,
        ISqlExpressionFactory sqlExpressionFactory,
        SqlAliasManager sqlAliasManager,
        bool allowOwnerJoin = true)
    {
        // We first find the select expression where principal tableExpressionBase is located
        // That is where we find shared tableExpressionBase to pull columns from or add joins
        var identifyingColumn = principalEntityProjection.BindKeyProperty(
            navigation.DeclaringEntityType.FindPrimaryKey()!.Properties.First());

        var expressions = GetPropertyExpressions(
            sqlExpressionFactory, sqlAliasManager, navigation, this, identifyingColumn, allowOwnerJoin);
        if (expressions is not var (propertyExpressions, complexPropertyExpressions))
        {
            return null;
        }

        var nullable = identifyingColumn.IsNullable
            || navigation.DeclaringEntityType.BaseType != null
            || !navigation.ForeignKey.IsRequiredDependent;
        var entityShaper = new RelationalStructuralTypeShaperExpression(
            navigation.TargetEntityType,
            new StructuralTypeProjectionExpression(navigation.TargetEntityType, propertyExpressions, complexPropertyExpressions, nullable),
            nullable);
        principalEntityProjection.AddNavigationBinding(navigation, entityShaper);

        return entityShaper;

        // Owned types don't support inheritance See https://github.com/dotnet/efcore/issues/9630
        // So there is no handling for dependent having hierarchy
        // TODO: The following code should also handle Function and SqlQuery mappings when supported on owned type
        static (Dictionary<IProperty, ColumnExpression>, Dictionary<IComplexProperty, Expression>)? GetPropertyExpressions(
            ISqlExpressionFactory sqlExpressionFactory,
            SqlAliasManager sqlAliasManager,
            INavigation navigation,
            SelectExpression selectExpression,
            ColumnExpression identifyingColumn,
            bool allowOwnerJoin)
        {
            var propertyExpressions = new Dictionary<IProperty, ColumnExpression>();
            var complexPropertyExpressions = new Dictionary<IComplexProperty, Expression>();
            var tableExpressionBase = selectExpression.GetTable(identifyingColumn).UnwrapJoin();
            var tableAlias = tableExpressionBase.GetRequiredAlias();
            if (tableExpressionBase is SelectExpression subquery)
            {
                // If identifying column is from a subquery then the owner table is inside subquery
                // so we need to traverse in
                var subqueryIdentifyingColumn = (ColumnExpression)subquery.Projection
                    .Single(e => string.Equals(e.Alias, identifyingColumn.Name, StringComparison.OrdinalIgnoreCase))
                    .Expression;
                // when an owned entity projected with a CROSS APPLY, identifying column comes from
                // the owner table selectExpression instead of the subquery
                var ownerInSubquery = subquery.ContainsReferencedTable(subqueryIdentifyingColumn);
                var subquerySelectExpression = ownerInSubquery ? subquery : selectExpression;
                var prevTableCount = selectExpression._tables.Count;
                var subqueryExpressions = GetPropertyExpressions(
                    sqlExpressionFactory, sqlAliasManager, navigation, subquerySelectExpression, subqueryIdentifyingColumn, allowOwnerJoin);
                if (subqueryExpressions is not var (subqueryPropertyExpressions, subqueryComplexPropertyExpressions))
                {
                    return null;
                }

                if (!ownerInSubquery && selectExpression._tables.Count > prevTableCount)
                {
                    // The owned table is appended to this select, after the CROSS APPLY. The subquery can't get
                    // reference to the separate owned table, so don't add the columns to the subquery projection
                    return subqueryExpressions;
                }

                var changeNullability = identifyingColumn.IsNullable && !subqueryIdentifyingColumn.IsNullable;
                foreach (var (property, columnExpression) in subqueryPropertyExpressions)
                {
                    var outerColumn = subquery.GenerateOuterColumn(tableAlias, columnExpression);
                    if (changeNullability)
                    {
                        outerColumn = outerColumn.MakeNullable();
                    }

                    propertyExpressions[property] = outerColumn;
                }

                foreach (var (complexProperty, complexShaper) in subqueryComplexPropertyExpressions)
                {
                    complexPropertyExpressions[complexProperty] = LiftComplexShaper(complexShaper, subquery, tableAlias, changeNullability);
                }

                return (propertyExpressions, complexPropertyExpressions);
            }

            // This is the select expression where owner table exists
            // where we would look for same table or generate joins
            var sourceTableForAnnotations = FindRootTableExpressionForColumn(selectExpression, identifyingColumn);
            var ownerType = navigation.DeclaringEntityType;
            var entityType = navigation.TargetEntityType;
            var principalMappings = ownerType.GetQueryMappings().Select(e => e.Table);
            var derivedType = ownerType.BaseType != null;
            var derivedTpt = derivedType && ownerType.GetMappingStrategy() == RelationalAnnotationNames.TptMappingStrategy;
            var parentNullable = identifyingColumn.IsNullable;
            var pkColumnsNullable = parentNullable
                || (derivedType && ownerType.GetMappingStrategy() != RelationalAnnotationNames.TphMappingStrategy);
            var newColumnsNullable = pkColumnsNullable
                || !navigation.ForeignKey.IsRequiredDependent
                || derivedType;
            if (derivedTpt)
            {
                principalMappings = principalMappings.Except(ownerType.BaseType!.GetQueryMappings().Select(e => e.Table));
            }

            var principalTables = principalMappings.ToList();
            var dependentTables = entityType.GetQueryMappings().Select(e => e.Table).ToList();
            var baseTableIndex = selectExpression._tables.FindIndex(teb => ReferenceEquals(teb.UnwrapJoin(), tableExpressionBase));
            var dependentMainTable = dependentTables[0];
            var tableMap = new Dictionary<ITableBase, string>();
            var keyProperties = entityType.FindPrimaryKey()!.Properties;
            if (tableExpressionBase is TableExpression)
            {
                // This has potential to pull data from existing table
                // PrincipalTables count will be 1 except for entity splitting
                var matchingTableIndex = principalTables.FindIndex(e => e == dependentMainTable);
                // If dependent main table is not sharing then there is no table sharing at all in fragment
                if (matchingTableIndex != -1)
                {
                    // Dependent is table sharing with principal in some form, we don't need to generate join to owner
                    // TableExpression from identifying column will point to base type for TPT
                    // This may not be table which originates Owned type
                    if (derivedTpt)
                    {
                        baseTableIndex =
                            selectExpression._tables.FindIndex(teb => ((TableExpression)teb.UnwrapJoin()).Table == principalTables[0]);
                    }

                    var tableIndex = baseTableIndex + matchingTableIndex;
                    var mainTableAlias = selectExpression.Tables[tableIndex].GetRequiredAlias();
                    tableMap[dependentMainTable] = mainTableAlias;
                    if (dependentTables.Count > 1)
                    {
                        var joinColumns = new List<ColumnExpression>();
                        foreach (var property in keyProperties)
                        {
                            var columnExpression = CreateColumnExpression(
                                property, dependentMainTable.FindColumn(property)!, mainTableAlias, pkColumnsNullable);
                            propertyExpressions[property] = columnExpression;
                            joinColumns.Add(columnExpression);
                        }

                        for (var i = 1; i < dependentTables.Count; i++)
                        {
                            var table = dependentTables[i];
                            matchingTableIndex = principalTables.FindIndex(e => e == table);
                            if (matchingTableIndex != -1)
                            {
                                // We don't need to generate join for this
                                tableMap[table] = selectExpression.Tables[baseTableIndex + matchingTableIndex].GetRequiredAlias();
                            }
                            else
                            {
                                var alias = sqlAliasManager.GenerateTableAlias(table);
                                TableExpressionBase tableExpression = new TableExpression(alias, table);
                                foreach (var annotation in sourceTableForAnnotations.GetAnnotations())
                                {
                                    tableExpression = tableExpression.AddAnnotation(annotation.Name, annotation.Value);
                                }

                                tableMap[table] = alias;

                                var innerColumns = keyProperties.Select(p => CreateColumnExpression(p, table, alias, nullable: false));
                                var joinPredicate = joinColumns
                                    .Zip(innerColumns, sqlExpressionFactory.Equal)
                                    .Aggregate(sqlExpressionFactory.AndAlso);

                                // Safe to append even after grouping: the fragment is joined on the dependent's own key,
                                // so it matches at most one row and adds no identifier.
                                selectExpression._tables.Add(new LeftJoinExpression(tableExpression, joinPredicate, prunable: true));
                            }
                        }
                    }

                    foreach (var property in entityType.GetProperties())
                    {
                        if (property.IsPrimaryKey()
                            && dependentTables.Count > 1)
                        {
                            continue;
                        }

                        var columnBase = dependentTables.Count == 1
                            ? dependentMainTable.FindColumn(property)!
                            : dependentTables.Select(e => e.FindColumn(property)).First(e => e != null)!;
                        propertyExpressions[property] = CreateColumnExpression(
                            property, columnBase, tableMap[columnBase.Table],
                            nullable: property.IsPrimaryKey() ? pkColumnsNullable : newColumnsNullable);
                    }

                    AddComplexPropertyExpressions(entityType, dependentTables, tableMap, newColumnsNullable, complexPropertyExpressions);

                    return (propertyExpressions, complexPropertyExpressions);
                }
            }

            // Either we encountered a custom table source or dependent is not sharing table
            // In either case we need to generate join to owner. The join and the identifier below are appended directly rather
            // than going through AddJoin, so the caller has to know that the select can still take them.
            if (!allowOwnerJoin)
            {
                return null;
            }

            var ownerJoinColumns = new List<ColumnExpression>();
            foreach (var property in navigation.ForeignKey.PrincipalKey.Properties)
            {
                var columnBase = principalTables.Select(e => e.FindColumn(property)).First(e => e != null)!;
                var columnExpression = CreateColumnExpression(property, columnBase, tableAlias, pkColumnsNullable);
                ownerJoinColumns.Add(columnExpression);
            }

            var ownedTableAlias = sqlAliasManager.GenerateTableAlias(dependentMainTable);
            TableExpressionBase ownedTable = new TableExpression(ownedTableAlias, dependentMainTable);
            foreach (var annotation in sourceTableForAnnotations.GetAnnotations())
            {
                ownedTable = ownedTable.AddAnnotation(annotation.Name, annotation.Value);
            }

            var outerJoinPredicate = ownerJoinColumns
                .Zip(
                    navigation.ForeignKey.Properties
                        .Select(p => CreateColumnExpression(p, dependentMainTable, ownedTableAlias, nullable: false)))
                .Select(i => sqlExpressionFactory.Equal(i.First, i.Second))
                .Aggregate(sqlExpressionFactory.AndAlso);
            selectExpression._tables.Add(new LeftJoinExpression(ownedTable, outerJoinPredicate));
            tableMap[dependentMainTable] = ownedTableAlias;
            if (dependentTables.Count > 1)
            {
                var joinColumns = new List<ColumnExpression>();
                foreach (var property in keyProperties)
                {
                    var columnExpression = CreateColumnExpression(
                        property, dependentMainTable.FindColumn(property)!, ownedTableAlias, newColumnsNullable);
                    propertyExpressions[property] = columnExpression;
                    joinColumns.Add(columnExpression);
                }

                for (var i = 1; i < dependentTables.Count; i++)
                {
                    var table = dependentTables[i];
                    var alias = sqlAliasManager.GenerateTableAlias(table);
                    TableExpressionBase tableExpression = new TableExpression(alias, table);
                    foreach (var annotation in sourceTableForAnnotations.GetAnnotations())
                    {
                        tableExpression = tableExpression.AddAnnotation(annotation.Name, annotation.Value);
                    }

                    tableMap[table] = alias;

                    var innerColumns = keyProperties.Select(p => CreateColumnExpression(p, table, alias, nullable: false));
                    var joinPredicate = joinColumns
                        .Zip(innerColumns, sqlExpressionFactory.Equal)
                        .Aggregate(sqlExpressionFactory.AndAlso);

                    selectExpression._tables.Add(new LeftJoinExpression(tableExpression, joinPredicate, prunable: true));
                }
            }

            foreach (var property in entityType.GetProperties())
            {
                if (property.IsPrimaryKey()
                    && dependentTables.Count > 1)
                {
                    continue;
                }

                var columnBase = dependentTables.Count == 1
                    ? dependentMainTable.FindColumn(property)!
                    : dependentTables.Select(e => e.FindColumn(property)).First(e => e != null)!;
                propertyExpressions[property] = CreateColumnExpression(
                    property, columnBase, tableMap[columnBase.Table],
                    nullable: newColumnsNullable);
            }

            AddComplexPropertyExpressions(entityType, dependentTables, tableMap, newColumnsNullable, complexPropertyExpressions);

            foreach (var property in keyProperties)
            {
                // Key properties declared on complex types aren't projected as properties of the entity type
                var keyColumn = propertyExpressions.TryGetValue(property, out var propertyExpression)
                    ? propertyExpression
                    : CreateColumnExpression(property, dependentMainTable.FindColumn(property)!, ownedTableAlias, newColumnsNullable);
                selectExpression._identifier.Add((keyColumn, property.GetKeyValueComparer()));
            }

            return (propertyExpressions, complexPropertyExpressions);
        }

        static void AddComplexPropertyExpressions(
            IEntityType entityType,
            List<ITableBase> dependentTables,
            Dictionary<ITableBase, string> tableMap,
            bool nullable,
            Dictionary<IComplexProperty, Expression> complexPropertyExpressions)
        {
            var mappings = dependentTables.Count == 1 ? null : entityType.GetQueryMappings().ToList();
            foreach (var complexProperty in entityType.GetComplexProperties())
            {
                var table = mappings == null
                    ? dependentTables[0]
                    : RelationalQueryableMethodTranslatingExpressionVisitor.FindTable(complexProperty, mappings);

                complexPropertyExpressions[complexProperty] = RelationalQueryableMethodTranslatingExpressionVisitor.ProcessComplexProperty(
                    complexProperty, table, tableMap[table], containerNullable: nullable);
            }
        }

        static Expression LiftComplexShaper(Expression shaper, SelectExpression subquery, string tableAlias, bool makeNullable)
        {
            switch (shaper)
            {
                case StructuralTypeShaperExpression
                {
                    ValueBufferExpression: StructuralTypeProjectionExpression projection
                } structuralShaper:
                {
                    var liftedShaper = structuralShaper.Update(
                        LiftStructuralProjectionFromSubquery(projection, subquery, tableAlias, projectionMap: null));

                    return makeNullable ? liftedShaper.MakeNullable() : liftedShaper;
                }

                case StructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression jsonQuery } jsonShaper:
                {
                    var liftedShaper = jsonShaper.Update(LiftJsonQueryFromSubquery(jsonQuery, subquery, tableAlias, projectionMap: null));

                    return makeNullable ? liftedShaper.MakeNullable() : liftedShaper;
                }

                // Like StructuralTypeProjectionExpression.MakeNullable, collections keep their nullability
                case CollectionResultExpression { QueryExpression: JsonQueryExpression jsonQuery } collectionResult:
                    return collectionResult.Update(LiftJsonQueryFromSubquery(jsonQuery, subquery, tableAlias, projectionMap: null));

                default:
                    throw new UnreachableException("Unexpected complex property binding on owned entity type.");
            }
        }

        static TableExpressionBase FindRootTableExpressionForColumn(SelectExpression select, ColumnExpression column)
        {
            var table = select.GetTable(column).UnwrapJoin();

            if (table is SetOperationBase setOperationBase)
            {
                table = setOperationBase.Source1;
            }

            if (table is SelectExpression innerSelect)
            {
                var matchingProjection = (ColumnExpression)innerSelect.Projection.Single(p => p.Alias == column.Name).Expression;

                return FindRootTableExpressionForColumn(innerSelect, matchingProjection);
            }

            return table;
        }
    }

    /// <summary>
    ///     Retrieves the <see cref="TableExpressionBase" /> referenced by the given column, looking it up on this
    ///     <see cref="SelectExpression" /> based on its alias.
    /// </summary>
    public TableExpressionBase GetTable(ColumnExpression column)
        => GetTable(column, out _);

    /// <summary>
    ///     Retrieves the <see cref="TableExpressionBase" /> referenced by the given column, looking it up on this
    ///     <see cref="SelectExpression" /> based on its alias.
    /// </summary>
    public TableExpressionBase GetTable(ColumnExpression column, out int tableIndex)
        => TryGetTable(column, out var table, out tableIndex)
            ? table
            : throw new InvalidOperationException($"Table not found with alias '{column.TableAlias}'");

    private bool ContainsReferencedTable(ColumnExpression column)
        => TryGetTable(column, out _, out _);

    private bool TryGetTable(ColumnExpression column, [NotNullWhen(true)] out TableExpressionBase? table, out int tableIndex)
    {
        for (var i = 0; i < _tables.Count; i++)
        {
            var t = _tables[i];
            if (t.UnwrapJoin().Alias == column.TableAlias)
            {
                table = t;
                tableIndex = i;
                return true;
            }
        }

        table = null;
        tableIndex = 0;
        return false;
    }

    private enum JoinType
    {
        InnerJoin,
        LeftJoin,
        RightJoin,
        FullJoin,
        CrossJoin,
        CrossApply,
        OuterApply
    }

    private Expression AddJoin(
        JoinType joinType,
        SelectExpression innerSelect,
        Expression outerShaper,
        Expression innerShaper,
        SqlExpression? joinPredicate = null,
        bool isToOneJoin = false,
        bool isPrunableJoin = false)
    {
        var outerNullable = joinType is JoinType.RightJoin or JoinType.FullJoin;
        var innerNullable = joinType is JoinType.LeftJoin or JoinType.OuterApply or JoinType.FullJoin;

        // #30915: when the nullable side of an outer join projects a non-entity structure (anonymous type / DTO /
        // GroupBy-with-aggregate), the shaper would construct that object even on a no-match (all-NULL) row, throwing
        // "Nullable object must have a value". The text below describes the inner side (LEFT JOIN / OUTER APPLY / FULL JOIN); the
        // outer side of a RIGHT/FULL join is handled symmetrically in the block that follows.
        // Inject a marker column into innerSelect now, *before* the AddJoin below pushes
        // innerSelect into a subquery: the pushdown lifts the marker constant into that subquery ("1 AS marker") and references
        // it as an outer column, so the outer join nulls it on no-match rows. If we instead added the constant after the join, it
        // would be inlined into the combined SELECT and never become NULL. The standalone marker binding returned here is bound
        // against innerSelect; it is remapped alongside the inner shaper in each branch below so it stays valid, then recorded
        // against the finalized inner-shaper node (consumed later by the projection binder). We do NOT wrap the inner shaper.
        // We record for ALL New/MemberInit inner shapers, reference-type and value-type alike (the condition does not inspect
        // innerShaper.Type). Reference types are gated to null and value-type MemberInit shapes to a zeroed struct on a no-match
        // row (see GateNonEntityOnNullabilityMarker). Constructor-bound value types (positional record structs, ValueTuple) are
        // also NewExpressions and so match here, but they fail to translate at an earlier point, so their marker is injected yet
        // never consumed -- harmless dead weight we do not bother to exclude, since detecting it would duplicate that later gate.
        var outerMarkerColumn = outerNullable ? FindNonNullableMarkerColumn(this) : null;
        var innerMarkerColumn = innerNullable ? FindNonNullableMarkerColumn(innerSelect) : null;

        var recordNullabilityMarker = innerNullable
            && innerShaper is NewExpression or MemberInitExpression;
        var gateScalarInnerShaper = innerNullable
            && innerMarkerColumn is not null
            && innerShaper is not (StructuralTypeShaperExpression or NewExpression or MemberInitExpression)
            && !ReferencesSelectExpression(innerShaper, innerSelect);
        Expression? markerBinding = recordNullabilityMarker
            ? InjectNullabilityMarker(innerSelect)
            : gateScalarInnerShaper
                ? InjectColumnNullabilityMarker(innerSelect, innerMarkerColumn!)
                : null;

        // The same applies to the OUTER side of a RIGHT/FULL join, which becomes the nullable side. The marker is injected into
        // this select before the join below pushes it into a subquery (which happens for the cases that can be fixed, such as a
        // GroupBy or a Limit/Offset/Distinct outer); it is then remapped alongside the outer shaper in each branch.
        var recordOuterNullabilityMarker = outerNullable
            && outerShaper is NewExpression or MemberInitExpression;
        var gateScalarOuterShaper = outerNullable
            && outerMarkerColumn is not null
            && outerShaper is not (StructuralTypeShaperExpression or NewExpression or MemberInitExpression)
            && !ReferencesSelectExpression(outerShaper, this);
        Expression? outerMarkerBinding = recordOuterNullabilityMarker
            ? InjectNullabilityMarker(this)
            : gateScalarOuterShaper
                ? InjectColumnNullabilityMarker(this, outerMarkerColumn!)
                : null;

        AddJoin(joinType, ref innerSelect, out _, joinPredicate, isToOneJoin, isPrunableJoin);

        var outerTableAliases = outerNullable ? GetTableAliases(_tables, _tables.Count - 1) : null;
        var innerTableAliases = innerNullable ? GetTableAliases(innerSelect._tables, innerSelect._tables.Count) : null;

        var transparentIdentifierType = TransparentIdentifierFactory.Create(outerShaper.Type, innerShaper.Type);
        var outerMemberInfo = transparentIdentifierType.GetTypeInfo().GetDeclaredField("Outer")!;
        var innerMemberInfo = transparentIdentifierType.GetTypeInfo().GetDeclaredField("Inner")!;
        var outerClientEval = _clientProjections.Count > 0;
        var innerClientEval = innerSelect._clientProjections.Count > 0;

        if (outerClientEval)
        {
            if (outerNullable)
            {
                for (var i = 0; i < _clientProjections.Count; i++)
                {
                    _clientProjections[i] = MakeNullable(_clientProjections[i], true, outerMarkerColumn, outerTableAliases);
                }
            }

            // Outer projection are already populated
            if (innerClientEval)
            {
                // Add inner to projection and update indexes
                var indexMap = new int[innerSelect._clientProjections.Count];
                for (var i = 0; i < innerSelect._clientProjections.Count; i++)
                {
                    var projectionToAdd = innerSelect._clientProjections[i];
                    projectionToAdd = MakeNullable(projectionToAdd, innerNullable, innerMarkerColumn, innerTableAliases);
                    _clientProjections.Add(projectionToAdd);
                    _aliasForClientProjections.Add(innerSelect._aliasForClientProjections[i]);
                    indexMap[i] = _clientProjections.Count - 1;
                }

                innerSelect._clientProjections.Clear();
                innerSelect._aliasForClientProjections.Clear();

                var indexRemapper = new ProjectionIndexRemappingExpressionVisitor(innerSelect, this, indexMap);
                innerShaper = indexRemapper.Visit(innerShaper);
                markerBinding = markerBinding is null ? null : indexRemapper.Visit(markerBinding);
            }
            else
            {
                // Apply inner projection mapping and convert projection member binding to indexes
                var mapping = ConvertProjectionMappingToClientProjections(
                    innerSelect._projectionMapping, innerNullable, innerMarkerColumn, innerTableAliases);
                var memberToIndexConverter = new ProjectionMemberToIndexConvertingExpressionVisitor(this, mapping);
                innerShaper = memberToIndexConverter.Visit(innerShaper);
                markerBinding = markerBinding is null ? null : memberToIndexConverter.Visit(markerBinding);
            }
        }
        else
        {
            // Depending on inner, we may either need to populate outer projection or update projection members
            if (innerClientEval)
            {
                // Since inner projections are populated, we need to populate outer also
                var mapping = ConvertProjectionMappingToClientProjections(
                    _projectionMapping, outerNullable, outerMarkerColumn, outerTableAliases);
                var outerToIndexConverter = new ProjectionMemberToIndexConvertingExpressionVisitor(this, mapping);
                outerShaper = outerToIndexConverter.Visit(outerShaper);
                outerMarkerBinding = outerMarkerBinding is null ? null : outerToIndexConverter.Visit(outerMarkerBinding);

                var indexMap = new int[innerSelect._clientProjections.Count];
                for (var i = 0; i < innerSelect._clientProjections.Count; i++)
                {
                    var projectionToAdd = innerSelect._clientProjections[i];
                    projectionToAdd = MakeNullable(projectionToAdd, innerNullable, innerMarkerColumn, innerTableAliases);
                    _clientProjections.Add(projectionToAdd);
                    _aliasForClientProjections.Add(innerSelect._aliasForClientProjections[i]);
                    indexMap[i] = _clientProjections.Count - 1;
                }

                innerSelect._clientProjections.Clear();
                innerSelect._aliasForClientProjections.Clear();

                var indexRemapper = new ProjectionIndexRemappingExpressionVisitor(innerSelect, this, indexMap);
                innerShaper = indexRemapper.Visit(innerShaper);
                markerBinding = markerBinding is null ? null : indexRemapper.Visit(markerBinding);
            }
            else
            {
                var projectionMapping = new Dictionary<ProjectionMember, Expression>();
                var mapping = new Dictionary<ProjectionMember, ProjectionMember>();

                foreach (var (projectionMember, expression) in _projectionMapping)
                {
                    var remappedProjectionMember = projectionMember.Prepend(outerMemberInfo);
                    mapping[projectionMember] = remappedProjectionMember;
                    projectionMapping[remappedProjectionMember] = MakeNullable(expression, outerNullable, outerMarkerColumn, outerTableAliases);
                }

                var outerRemapper = new ProjectionMemberRemappingExpressionVisitor(this, mapping);
                outerShaper = outerRemapper.Visit(outerShaper);

                // #30915: the outer remap above may rebuild New/MemberInit nodes recorded as nullability-marker keys;
                // re-key each such marker onto its rebuilt node. See the method for the full rationale and fail-safe.
                RekeyNonEntityNullabilityMarkersAfterOuterShaperRemap(outerRemapper, mapping);
                outerMarkerBinding = outerMarkerBinding is null ? null : outerRemapper.Visit(outerMarkerBinding);

                mapping.Clear();

                foreach (var (projectionMember, expression) in innerSelect._projectionMapping)
                {
                    var remappedProjectionMember = projectionMember.Prepend(innerMemberInfo);
                    mapping[projectionMember] = remappedProjectionMember;
                    projectionMapping[remappedProjectionMember] = MakeNullable(expression, innerNullable, innerMarkerColumn, innerTableAliases);
                }

                var memberRemapper = new ProjectionMemberRemappingExpressionVisitor(this, mapping);
                innerShaper = memberRemapper.Visit(innerShaper);
                markerBinding = markerBinding is null ? null : memberRemapper.Visit(markerBinding);
                _projectionMapping = projectionMapping;
                innerSelect._projectionMapping.Clear();
            }
        }

        if (outerNullable)
        {
            outerShaper = new EntityShaperNullableMarkingExpressionVisitor().Visit(outerShaper);
        }

        if (innerNullable)
        {
            innerShaper = new EntityShaperNullableMarkingExpressionVisitor().Visit(innerShaper);
        }

        if (gateScalarInnerShaper && markerBinding is not null)
        {
            innerShaper = Expression.Condition(
                Expression.Equal(markerBinding, Expression.Constant(null, markerBinding.Type)),
                Expression.Default(innerShaper.Type),
                innerShaper);
        }

        if (gateScalarOuterShaper && outerMarkerBinding is not null)
        {
            outerShaper = Expression.Condition(
                Expression.Equal(outerMarkerBinding, Expression.Constant(null, outerMarkerBinding.Type)),
                Expression.Default(outerShaper.Type),
                outerShaper);
        }

        if (recordNullabilityMarker)
        {
            TryRecordNonEntityNullabilityMarker(innerShaper, markerBinding);
        }

        if (recordOuterNullabilityMarker)
        {
            TryRecordNonEntityNullabilityMarker(outerShaper, outerMarkerBinding);
        }

        return New(
            transparentIdentifierType.GetTypeInfo().DeclaredConstructors.Single(),
            [outerShaper, innerShaper], outerMemberInfo, innerMemberInfo);
    }

    // Holder whose single member supplies the MemberInfo used as the projection-member key for the #30915 nullability marker.
    // It just needs to be a stable, unique MemberInfo that never collides with a real projected member. The MemberInfo.Name is
    // PascalCase ("Marker") to satisfy C# naming conventions, but it must NOT leak into the generated SQL as the column alias -
    // EF's convention for synthesized internal columns is lowercase (cf. ApplyDefaultIfEmpty's "empty"). The alias is therefore
    // forced to NullabilityMarkerAlias ("marker") wherever a projection alias would otherwise be derived from this member's name.
    private static class NullabilityMarkerHolder
    {
#pragma warning disable CS0649 // Never assigned: only its MemberInfo (field name) is used as a synthetic projection-member key.
        public static readonly int Marker;
#pragma warning restore CS0649
    }

    // The lowercase SQL alias used for the synthesized #30915 nullability marker column (matching the convention of other
    // synthesized internal columns such as "empty"). Decoupled from the PascalCase NullabilityMarkerHolder.Marker field name.
    private const string NullabilityMarkerAlias = "marker";

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Shared with RelationalProjectionBindingExpressionVisitor so the outer-projection re-binding of the marker keys off the same
    ///     synthetic member, ensuring GetProjectionAlias forces the lowercase alias for the marker on the outer SELECT too.
    /// </remarks>
    [EntityFrameworkInternal]
    public static readonly MemberInfo NullabilityMarkerMemberInfo
        = typeof(NullabilityMarkerHolder).GetField(nameof(NullabilityMarkerHolder.Marker))!;

    // A synthetic projection member used as the key for the #30915 nullability marker in the nullable side's _projectionMapping.
    private static readonly ProjectionMember NullabilityMarkerProjectionMember
        = new ProjectionMember().Append(NullabilityMarkerMemberInfo);

    // Returns the SQL alias for a projection-mapping entry. Normally the member name, but the #30915 nullability marker member is
    // forced to the lowercase NullabilityMarkerAlias so the synthesized column never appears in SQL as PascalCase "Marker".
    // KNOWN, HARMLESS: when a user projection has a member literally named "marker" alongside the projected nullable object,
    // the synthesized marker uniquifies cleanly at every subquery level (alias "marker0" - AddToProjection dedups whenever
    // Alias != null), but the OUTERMOST SELECT carries a cosmetic duplicate output alias ("marker"/"marker") because the
    // top-level projection never uniquifies output names (for ANY projection - EF binds the result set by ordinal). This is
    // legal SQL and self-heals under composition (the level becomes a subquery and dedups). Verified by tests
    // User_member_named_marker_does_not_collide_with_synthetic_marker (subquery level) and
    // Composed_user_marker_projection_into_subquery_self_heals (composition). Do not "fix" this as a bug.
    private static string? GetProjectionAlias(ProjectionMember projectionMember)
        => Equals(projectionMember.Last, NullabilityMarkerMemberInfo) ? NullabilityMarkerAlias : projectionMember.Last?.Name;

    // Injects a constant "marker" projection into nullableSideSelect (the select on the nullable side of an outer join: the inner
    // select, or for RIGHT/FULL joins this select as the outer) and returns a ProjectionBindingExpression (typed int?) bound
    // against it, in whichever projection representation it is currently using (client projections vs. projection mapping). The
    // caller remaps the returned binding alongside that side's shaper; after the outer join the marker reads NULL exactly on
    // no-match rows.
    private static ProjectionBindingExpression InjectNullabilityMarker(SelectExpression nullableSideSelect)
    {
        // A SqlFragmentExpression is used (rather than a SqlConstantExpression) because it is exempt from the type-mapping
        // postprocessor's "everything must have a type mapping" rule (a standalone projected constant cannot have a mapping
        // inferred for it, and would otherwise throw NullTypeMappingInSqlTree). Because the marker is also *read* by the shaper
        // (the #30915 null-gate reads it as int?), it is given the default int type mapping so the reader knows how to read it;
        // the postprocessor leaves SqlFragmentExpression's mapping untouched.
        var marker = new SqlFragmentExpression("1", typeof(int), IntTypeMapping.Default);

        if (nullableSideSelect._clientProjections.Count > 0)
        {
            nullableSideSelect._clientProjections.Add(marker);
            nullableSideSelect._aliasForClientProjections.Add(NullabilityMarkerAlias);
            return new ProjectionBindingExpression(nullableSideSelect, nullableSideSelect._clientProjections.Count - 1, typeof(int?));
        }

        nullableSideSelect._projectionMapping[NullabilityMarkerProjectionMember] = marker;
        return new ProjectionBindingExpression(nullableSideSelect, NullabilityMarkerProjectionMember, typeof(int?));
    }

    private static ProjectionBindingExpression InjectColumnNullabilityMarker(
        SelectExpression nullableSideSelect,
        ColumnExpression markerColumn)
    {
        var markerType = markerColumn.Type.MakeNullable();
        if (nullableSideSelect._clientProjections.Count > 0)
        {
            nullableSideSelect._clientProjections.Add(markerColumn);
            nullableSideSelect._aliasForClientProjections.Add(NullabilityMarkerAlias);
            return new ProjectionBindingExpression(nullableSideSelect, nullableSideSelect._clientProjections.Count - 1, markerType);
        }

        nullableSideSelect._projectionMapping[NullabilityMarkerProjectionMember] = markerColumn;
        return new ProjectionBindingExpression(nullableSideSelect, NullabilityMarkerProjectionMember, markerType);
    }

    private static bool ReferencesSelectExpression(Expression expression, SelectExpression selectExpression)
    {
        var finder = new SelectExpressionReferenceFindingExpressionVisitor(selectExpression);
        finder.Visit(expression);
        return finder.Found;
    }

    private sealed class SelectExpressionReferenceFindingExpressionVisitor(SelectExpression selectExpression) : ExpressionVisitor
    {
        public bool Found { get; private set; }

        public override Expression? Visit(Expression? node)
        {
            if (Found || node is null)
            {
                return node;
            }

            if (node is ProjectionBindingExpression projectionBinding
                && ReferenceEquals(projectionBinding.QueryExpression, selectExpression))
            {
                Found = true;
                return node;
            }

            return base.Visit(node);
        }
    }

    private void AddJoin(
        JoinType joinType,
        ref SelectExpression innerSelect,
        out bool innerPushdownOccurred,
        SqlExpression? joinPredicate = null,
        bool isToOneJoin = false,
        bool isPrunableJoin = false)
    {
        innerPushdownOccurred = false;
        // Try to convert Apply to normal join
        if (joinType is JoinType.CrossApply or JoinType.OuterApply)
        {
            var limit = innerSelect.Limit;
            var offset = innerSelect.Offset;
            if (!innerSelect.IsDistinct
                || (limit == null && offset == null))
            {
                innerSelect.Limit = null;
                innerSelect.Offset = null;

                var originalInnerSelectPredicate = innerSelect.GroupBy.Count > 0
                    ? innerSelect.Having
                    : innerSelect.Predicate;

                joinPredicate = TryExtractJoinKey(
                    this, innerSelect, allowNonEquality: limit == null && offset == null, out var nullKeysMatch);
                if (joinPredicate != null)
                {
                    var containsOuterReference = new SelectExpressionCorrelationFindingExpressionVisitor(this)
                        .ContainsOuterReference(innerSelect);
                    if (!containsOuterReference)
                    {
                        if (limit != null || offset != null)
                        {
                            var partitions = new List<SqlExpression>();
                            GetPartitions(innerSelect, joinPredicate, partitions);
                            var rowNumberExpression = new RowNumberExpression(
                                partitions, GetRowNumberOrderings(innerSelect.Orderings, innerSelect._identifier),
                                (limit ?? offset)!.TypeMapping);
                            innerSelect.ClearOrdering();

                            joinPredicate = innerSelect.PushdownIntoSubqueryInternal().Remap(joinPredicate);

                            var outerColumn = ((SelectExpression)innerSelect.Tables[0]).GenerateOuterColumn(
                                innerSelect.Tables[0].Alias!, rowNumberExpression, "row");
                            SqlExpression? offsetPredicate = null;
                            SqlExpression? limitPredicate = null;
                            if (offset != null)
                            {
                                offsetPredicate = new SqlBinaryExpression(
                                    ExpressionType.LessThan, offset, outerColumn, typeof(bool), joinPredicate.TypeMapping);
                            }

                            if (limit != null)
                            {
                                if (offset != null)
                                {
                                    limit = offset is SqlConstantExpression offsetConstant
                                        && limit is SqlConstantExpression limitConstant
                                            ? new SqlConstantExpression(
                                                (int)offsetConstant.Value! + (int)limitConstant.Value!,
                                                limit.TypeMapping)
                                            : new SqlBinaryExpression(ExpressionType.Add, offset, limit, limit.Type, limit.TypeMapping);
                                }

                                limitPredicate = new SqlBinaryExpression(
                                    ExpressionType.LessThanOrEqual, outerColumn, limit, typeof(bool), joinPredicate.TypeMapping);
                            }

                            var predicate = offsetPredicate != null
                                ? limitPredicate != null
                                    ? new SqlBinaryExpression(
                                        ExpressionType.AndAlso, offsetPredicate, limitPredicate, typeof(bool),
                                        joinPredicate.TypeMapping)
                                    : offsetPredicate
                                : limitPredicate;
                            innerSelect.ApplyPredicate(predicate!);
                        }

                        // SqlNullabilityProcessor.ProcessJoinPredicate gives a lone equality in a join predicate LINQ equijoin
                        // semantics, where null equals nothing. When null keys should match, as they did in the subquery's WHERE,
                        // the equality is given an always-true partner, as CreateJoinPredicate does for an anonymous type with a
                        // single property, so that it's processed with C# null semantics instead.
                        if (nullKeysMatch)
                        {
                            joinPredicate = new SqlBinaryExpression(
                                ExpressionType.AndAlso,
                                joinPredicate,
                                new SqlConstantExpression(true, joinPredicate.TypeMapping),
                                typeof(bool),
                                joinPredicate.TypeMapping);
                        }

                        AddJoin(
                            joinType == JoinType.CrossApply ? JoinType.InnerJoin : JoinType.LeftJoin,
                            ref innerSelect,
                            out innerPushdownOccurred,
                            joinPredicate,
                            isToOneJoin,
                            isPrunableJoin);

                        return;
                    }

                    if (originalInnerSelectPredicate != null)
                    {
                        if (innerSelect.GroupBy.Count > 0)
                        {
                            innerSelect.Having = originalInnerSelectPredicate;
                        }
                        else
                        {
                            innerSelect.Predicate = originalInnerSelectPredicate;
                        }
                    }

                    joinPredicate = null;
                }

                // Order matters Apply Offset before Limit
                if (offset != null)
                {
                    innerSelect.ApplyOffset(offset);
                }

                if (limit != null)
                {
                    innerSelect.ApplyLimit(limit);
                }
            }
        }

        if (Limit != null
            || Offset != null
            || IsDistinct
            || GroupBy.Count > 0
            // When the outer becomes nullable (RIGHT/FULL JOIN), an outer predicate must be applied before the join; otherwise it
            // would be rendered as a post-join WHERE that incorrectly filters out the unmatched inner rows (where the outer is null).
            || (joinType is JoinType.RightJoin or JoinType.FullJoin && Predicate != null))
        {
            var sqlRemappingVisitor = PushdownIntoSubqueryInternal();
            innerSelect = sqlRemappingVisitor.Remap(innerSelect);
            joinPredicate = sqlRemappingVisitor.Remap(joinPredicate);
        }

        if (innerSelect.Limit != null
            || innerSelect.Offset != null
            || innerSelect.IsDistinct
            || innerSelect.Predicate != null
            || innerSelect.Tables.Count > 1
            || innerSelect.GroupBy.Count > 0)
        {
            joinPredicate = innerSelect.PushdownIntoSubqueryInternal().Remap(joinPredicate);
            innerPushdownOccurred = true;
        }

        // If this is a to-one join, then we know that it doesn't increase cardinality — the outer identifiers are already sufficient.
        // Skipping the inner's identifiers avoids unnecessary ORDER BY columns and projections (#29182).
        var needsInnerIdentifiers = !isToOneJoin || joinType is JoinType.RightJoin or JoinType.FullJoin;
        if (_identifier.Count == 0 || (innerSelect._identifier.Count == 0 && needsInnerIdentifiers))
        {
            // Either the outer and inner sides aren't uniquely identifiable; mark everything as non-uniquely-identifiable.
            _identifier.Clear();
            innerSelect._identifier.Clear();
        }
        else if (needsInnerIdentifiers)
        {
            // This is cardinality-increasing join - add identifiers from the inner.
            // Note that we do the same for right/full joins, since these make the outer identifiers nullable; that could mean that
            // multiple inner rows get the same NULL identifier.
            switch (joinType)
            {
                case JoinType.LeftJoin or JoinType.OuterApply:
                    _identifier.AddRange(innerSelect._identifier.Select(e => (e.Column.MakeNullable(), e.Comparer)));
                    break;

                case JoinType.RightJoin:
                    // Make the outer identifiers nullable, then add the inner identifiers
                    for (var i = 0; i < _identifier.Count; i++)
                    {
                        var identifier = _identifier[i];
                        _identifier[i] = (identifier.Column.MakeNullable(), identifier.Comparer);
                    }

                    _identifier.AddRange(innerSelect._identifier);
                    break;

                case JoinType.FullJoin:
                    // Both sides may be unmatched, so make the outer identifiers nullable and add the inner identifiers made nullable.
                    for (var i = 0; i < _identifier.Count; i++)
                    {
                        var identifier = _identifier[i];
                        _identifier[i] = (identifier.Column.MakeNullable(), identifier.Comparer);
                    }

                    _identifier.AddRange(innerSelect._identifier.Select(e => (e.Column.MakeNullable(), e.Comparer)));
                    break;

                case JoinType.InnerJoin or JoinType.CrossJoin or JoinType.CrossApply:
                    _identifier.AddRange(innerSelect._identifier);
                    break;

                default:
                    throw new UnreachableException();
            }
        }

        var innerTable = innerSelect.Tables.Single();
        var joinTable = joinType switch
        {
            JoinType.InnerJoin => new InnerJoinExpression(innerTable, joinPredicate!, isPrunableJoin),
            JoinType.LeftJoin => new LeftJoinExpression(innerTable, joinPredicate!, isPrunableJoin),
            JoinType.RightJoin => new RightJoinExpression(innerTable, joinPredicate!),
            JoinType.FullJoin => new FullJoinExpression(innerTable, joinPredicate!),
            JoinType.CrossJoin => new CrossJoinExpression(innerTable),
            JoinType.CrossApply => new CrossApplyExpression(innerTable),
            JoinType.OuterApply => (TableExpressionBase)new OuterApplyExpression(innerTable),
            _ => throw new InvalidOperationException(CoreStrings.InvalidSwitch(nameof(joinType), joinType))
        };

        _tables.Add(joinTable);

        static void GetPartitions(SelectExpression select, SqlExpression sqlExpression, List<SqlExpression> partitions)
        {
            switch (sqlExpression)
            {
                case SqlBinaryExpression { OperatorType: ExpressionType.Equal } binary:
                {
                    partitions.Add(
                        binary.Left is ColumnExpression column && select.ContainsReferencedTable(column)
                            ? binary.Left
                            : binary.Right);

                    break;
                }

                case SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } binary:
                {
                    GetPartitions(select, binary.Left, partitions);
                    GetPartitions(select, binary.Right, partitions);

                    break;
                }
            }
        }

        static SqlExpression? TryExtractJoinKey(
            SelectExpression outer,
            SelectExpression inner,
            bool allowNonEquality,
            out bool nullKeysMatch)
        {
            nullKeysMatch = false;

            if (inner.Limit != null
                || inner.Offset != null)
            {
                return null;
            }

            var predicate = inner.GroupBy.Count > 0 ? inner.Having : inner.Predicate;
            if (predicate == null)
            {
                return null;
            }

            var outerColumnExpressions = new List<SqlExpression>();
            var joinPredicate = TryExtractJoinKey(
                outer,
                inner,
                predicate,
                outerColumnExpressions,
                allowNonEquality,
                out var updatedPredicate);

            if (joinPredicate != null)
            {
                var keyComparison = joinPredicate;
                joinPredicate = RemoveRedundantNullChecks(joinPredicate, outerColumnExpressions);

                // The predicate was the subquery's WHERE, where an equality has C# null semantics: null equals null. A correlation
                // which wants null keys to match nothing says so with a null check on the outer key - navigations and GroupJoin
                // generate "outer != null && outer == inner" - and removing that check above relies on the join predicate's
                // equijoin semantics instead. A lone equality without one has to keep matching null keys.
                nullKeysMatch = ReferenceEquals(joinPredicate, keyComparison)
                    && joinPredicate is SqlBinaryExpression { OperatorType: ExpressionType.Equal };
            }

            // we can't convert apply to join in case of distinct and group by, if the projection doesn't already contain the join keys
            // since we can't add the missing keys to the projection - only convert to join if all the keys are already there
            if (joinPredicate != null
                && (inner.IsDistinct
                    || inner.GroupBy.Count > 0))
            {
                var innerKeyColumns = new List<ColumnExpression>();
                PopulateInnerKeyColumns(inner, joinPredicate, innerKeyColumns);

                // if projection has already been applied we can use it directly
                // otherwise we extract future projection columns from projection mapping
                // and based on that we determine whether we can convert from APPLY to JOIN
                var projectionColumns = inner.Projection.Count > 0
                    ? inner.Projection.Select(p => p.Expression)
                    : ExtractColumnsFromProjectionMapping(inner._projectionMapping);

                foreach (var innerColumn in innerKeyColumns)
                {
                    if (!projectionColumns.Contains(innerColumn)
                        && !projectionColumns.Contains(innerColumn.MakeNullable()))
                    {
                        return null;
                    }
                }
            }

            if (inner.GroupBy.Count > 0)
            {
                inner.Having = updatedPredicate;
            }
            else
            {
                inner.Predicate = updatedPredicate;
            }

            return joinPredicate;

            static SqlExpression? TryExtractJoinKey(
                SelectExpression outer,
                SelectExpression inner,
                SqlExpression predicate,
                List<SqlExpression> outerColumnExpressions,
                bool allowNonEquality,
                out SqlExpression? updatedPredicate)
            {
                if (predicate is SqlBinaryExpression sqlBinaryExpression)
                {
                    var joinPredicate = ValidateKeyComparison(
                        outer, inner, sqlBinaryExpression, outerColumnExpressions, allowNonEquality);
                    if (joinPredicate != null)
                    {
                        updatedPredicate = null;

                        return joinPredicate;
                    }

                    if (sqlBinaryExpression.OperatorType == ExpressionType.AndAlso)
                    {
                        var leftJoinKey = TryExtractJoinKey(
                            outer, inner, sqlBinaryExpression.Left, outerColumnExpressions, allowNonEquality, out var leftPredicate);
                        var rightJoinKey = TryExtractJoinKey(
                            outer, inner, sqlBinaryExpression.Right, outerColumnExpressions, allowNonEquality, out var rightPredicate);

                        updatedPredicate = CombineNonNullExpressions(leftPredicate, rightPredicate);

                        return CombineNonNullExpressions(leftJoinKey, rightJoinKey);
                    }
                }

                updatedPredicate = predicate;

                return null;
            }

            static SqlBinaryExpression? ValidateKeyComparison(
                SelectExpression outer,
                SelectExpression inner,
                SqlBinaryExpression sqlBinaryExpression,
                List<SqlExpression> outerColumnExpressions,
                bool allowNonEquality)
            {
                if (sqlBinaryExpression.OperatorType == ExpressionType.Equal
                    || (allowNonEquality
                        && sqlBinaryExpression.OperatorType is ExpressionType.NotEqual
                            or ExpressionType.GreaterThan
                            or ExpressionType.GreaterThanOrEqual
                            or ExpressionType.LessThan
                            or ExpressionType.LessThanOrEqual))
                {
                    if (IsContainedSql(outer, sqlBinaryExpression.Left)
                        && IsContainedSql(inner, sqlBinaryExpression.Right))
                    {
                        outerColumnExpressions.Add(sqlBinaryExpression.Left);

                        return sqlBinaryExpression;
                    }

                    if (IsContainedSql(outer, sqlBinaryExpression.Right)
                        && IsContainedSql(inner, sqlBinaryExpression.Left))
                    {
                        outerColumnExpressions.Add(sqlBinaryExpression.Right);

                        var mirroredOperation = sqlBinaryExpression.OperatorType switch
                        {
                            ExpressionType.Equal => ExpressionType.Equal,
                            ExpressionType.NotEqual => ExpressionType.NotEqual,
                            ExpressionType.LessThan => ExpressionType.GreaterThan,
                            ExpressionType.LessThanOrEqual => ExpressionType.GreaterThanOrEqual,
                            ExpressionType.GreaterThan => ExpressionType.LessThan,
                            ExpressionType.GreaterThanOrEqual => ExpressionType.LessThanOrEqual,

                            _ => throw new UnreachableException($"Unexpected operator type '{sqlBinaryExpression.OperatorType}'.")
                        };

                        return new SqlBinaryExpression(
                            mirroredOperation,
                            sqlBinaryExpression.Right,
                            sqlBinaryExpression.Left,
                            sqlBinaryExpression.Type,
                            sqlBinaryExpression.TypeMapping);
                    }
                }

                // null checks are considered part of join key
                if (sqlBinaryExpression.OperatorType == ExpressionType.NotEqual)
                {
                    if (IsContainedSql(outer, sqlBinaryExpression.Left)
                        && sqlBinaryExpression.Right is SqlConstantExpression { Value: null })
                    {
                        return sqlBinaryExpression;
                    }

                    if (IsContainedSql(outer, sqlBinaryExpression.Right)
                        && sqlBinaryExpression.Left is SqlConstantExpression { Value: null })
                    {
                        return sqlBinaryExpression.Update(
                            sqlBinaryExpression.Right,
                            sqlBinaryExpression.Left);
                    }
                }

                return null;
            }

            static bool IsContainedSql(SelectExpression selectExpression, SqlExpression sqlExpression)
                => sqlExpression switch
                {
                    ColumnExpression columnExpression => selectExpression.ContainsReferencedTable(columnExpression),

                    // We check condition in a separate function to avoid matching structure of condition outside of case block
                    CaseExpression
                    {
                        Operand: null,
                        WhenClauses: [{ Result: ColumnExpression resultColumn } whenClause],
                        ElseResult: null
                    }
                        => IsContainedCondition(selectExpression, whenClause.Test)
                        && selectExpression.ContainsReferencedTable(resultColumn),

                    _ => false
                };

            static bool IsContainedCondition(SelectExpression selectExpression, SqlExpression condition)
            {
                if (condition is not SqlBinaryExpression
                    {
                        OperatorType: ExpressionType.AndAlso or ExpressionType.OrElse or ExpressionType.NotEqual
                    } sqlBinaryExpression)
                {
                    return false;
                }

                if (sqlBinaryExpression.OperatorType == ExpressionType.NotEqual)
                {
                    // We don't check left/right inverted because we generate this.
                    return sqlBinaryExpression is { Left: ColumnExpression column, Right: SqlConstantExpression { Value: null } }
                        && selectExpression.ContainsReferencedTable(column);
                }

                return IsContainedCondition(selectExpression, sqlBinaryExpression.Left)
                    && IsContainedCondition(selectExpression, sqlBinaryExpression.Right);
            }

            static void PopulateInnerKeyColumns(
                SelectExpression select,
                SqlExpression joinPredicate,
                List<ColumnExpression> resultColumns)
            {
                switch (joinPredicate)
                {
                    case SqlBinaryExpression binary:
                        PopulateInnerKeyColumns(select, binary.Left, resultColumns);
                        PopulateInnerKeyColumns(select, binary.Right, resultColumns);
                        break;
                    case ColumnExpression columnExpression when select.ContainsReferencedTable(columnExpression):
                        resultColumns.Add(columnExpression);
                        break;
                }
            }

            static List<ColumnExpression> ExtractColumnsFromProjectionMapping(
                IDictionary<ProjectionMember, Expression> projectionMapping)
            {
                var result = new List<ColumnExpression>();
                foreach (var (_, expression) in projectionMapping)
                {
                    if (expression is StructuralTypeProjectionExpression projection)
                    {
                        foreach (var property in projection.StructuralType.GetPropertiesInHierarchy())
                        {
                            result.Add(projection.BindProperty(property));
                        }

                        if (projection.DiscriminatorExpression is ColumnExpression discriminatorColumn)
                        {
                            result.Add(discriminatorColumn);
                        }
                    }
                    else if (expression is ColumnExpression column)
                    {
                        result.Add(column);
                    }
                }

                return result;
            }

            static SqlExpression? CombineNonNullExpressions(SqlExpression? left, SqlExpression? right)
                => left != null
                    ? right != null
                        ? new SqlBinaryExpression(ExpressionType.AndAlso, left, right, left.Type, left.TypeMapping)
                        : left
                    : right;

            static SqlExpression? RemoveRedundantNullChecks(SqlExpression predicate, List<SqlExpression> outerColumnExpressions)
            {
                // A single key comparison join predicate is processed with SQL null semantics in SqlNullabilityProcessor, so the
                // outer key null check is genuinely redundant and is removed. But when the predicate is compound (e.g. the collection
                // navigation has an additional filter), it's expanded with C# null semantics, which would incorrectly match rows where
                // both keys are null. In that case the null check on a nullable outer key (e.g. the principal entity is reached through
                // an optional navigation) must be kept to suppress that compensation. See #35706.
                var keepNullableKeyChecks = CountNonNullCheckConjuncts(predicate, outerColumnExpressions) > 1;

                return Rewrite(predicate, outerColumnExpressions, keepNullableKeyChecks);

                static SqlExpression? Rewrite(
                    SqlExpression predicate,
                    List<SqlExpression> outerColumnExpressions,
                    bool keepNullableKeyChecks)
                {
                    if (predicate is SqlBinaryExpression sqlBinaryExpression)
                    {
                        if (sqlBinaryExpression.OperatorType == ExpressionType.NotEqual
                            && outerColumnExpressions.Contains(sqlBinaryExpression.Left)
                            && sqlBinaryExpression.Right is SqlConstantExpression { Value: null }
                            && !(keepNullableKeyChecks && sqlBinaryExpression.Left is ColumnExpression { IsNullable: true }))
                        {
                            return null;
                        }

                        if (sqlBinaryExpression.OperatorType == ExpressionType.AndAlso)
                        {
                            var leftPredicate = Rewrite(sqlBinaryExpression.Left, outerColumnExpressions, keepNullableKeyChecks);
                            var rightPredicate = Rewrite(sqlBinaryExpression.Right, outerColumnExpressions, keepNullableKeyChecks);

                            return CombineNonNullExpressions(leftPredicate, rightPredicate);
                        }
                    }

                    return predicate;
                }

                // Counts the non-null-check conjuncts in the extracted join predicate; when more than one remains the resulting join
                // predicate is a conjunction subject to C# null semantics expansion.
                static int CountNonNullCheckConjuncts(SqlExpression predicate, List<SqlExpression> outerColumnExpressions)
                    => predicate is SqlBinaryExpression { OperatorType: ExpressionType.AndAlso } andAlso ? CountNonNullCheckConjuncts(andAlso.Left, outerColumnExpressions) + CountNonNullCheckConjuncts(andAlso.Right, outerColumnExpressions) : predicate is SqlBinaryExpression { OperatorType: ExpressionType.NotEqual, Right: SqlConstantExpression { Value: null } } nullCheck && outerColumnExpressions.Contains(nullCheck.Left) ? 0 : 1;
            }
        }
    }

    /// <summary>
    ///     Adds the given <see cref="SelectExpression" /> to table sources using INNER JOIN.
    /// </summary>
    /// <param name="innerSelectExpression">A <see cref="SelectExpression" /> to join with.</param>
    /// <param name="joinPredicate">A predicate to use for the join.</param>
    public void AddInnerJoin(SelectExpression innerSelectExpression, SqlExpression joinPredicate)
        => AddJoin(JoinType.InnerJoin, ref innerSelectExpression, out _, joinPredicate);

    /// <summary>
    ///     Adds the given <see cref="SelectExpression" /> to table sources using LEFT JOIN.
    /// </summary>
    /// <param name="innerSelectExpression">A <see cref="SelectExpression" /> to join with.</param>
    /// <param name="joinPredicate">A predicate to use for the join.</param>
    public void AddLeftJoin(SelectExpression innerSelectExpression, SqlExpression joinPredicate)
        => AddJoin(JoinType.LeftJoin, ref innerSelectExpression, out _, joinPredicate);

    /// <summary>
    ///     Adds the given <see cref="SelectExpression" /> to table sources using FULL JOIN.
    /// </summary>
    /// <param name="innerSelectExpression">A <see cref="SelectExpression" /> to join with.</param>
    /// <param name="joinPredicate">A predicate to use for the join.</param>
    public void AddFullJoin(SelectExpression innerSelectExpression, SqlExpression joinPredicate)
        => AddJoin(JoinType.FullJoin, ref innerSelectExpression, out _, joinPredicate);

    /// <summary>
    ///     Adds the given <see cref="SelectExpression" /> to table sources using CROSS JOIN.
    /// </summary>
    /// <param name="innerSelectExpression">A <see cref="SelectExpression" /> to join with.</param>
    public void AddCrossJoin(SelectExpression innerSelectExpression)
        => AddJoin(JoinType.CrossJoin, ref innerSelectExpression, out _);

    /// <summary>
    ///     Adds the given <see cref="SelectExpression" /> to table sources using CROSS APPLY.
    /// </summary>
    /// <param name="innerSelectExpression">A <see cref="SelectExpression" /> to join with.</param>
    public void AddCrossApply(SelectExpression innerSelectExpression)
        => AddJoin(JoinType.CrossApply, ref innerSelectExpression, out _);

    /// <summary>
    ///     Adds the given <see cref="SelectExpression" /> to table sources using OUTER APPLY.
    /// </summary>
    /// <param name="innerSelectExpression">A <see cref="SelectExpression" /> to join with.</param>
    public void AddOuterApply(SelectExpression innerSelectExpression)
        => AddJoin(JoinType.OuterApply, ref innerSelectExpression, out _);

    /// <summary>
    ///     Adds the query expression of the given <see cref="ShapedQueryExpression" /> to table sources using INNER JOIN and combine shapers.
    /// </summary>
    /// <param name="innerSource">A <see cref="ShapedQueryExpression" /> to join with.</param>
    /// <param name="joinPredicate">A predicate to use for the join.</param>
    /// <param name="outerShaper">An expression for outer shaper.</param>
    /// <returns>An expression which shapes the result of this join.</returns>
    public Expression AddInnerJoin(
        ShapedQueryExpression innerSource,
        SqlExpression joinPredicate,
        Expression outerShaper)
        => AddJoin(
            JoinType.InnerJoin, (SelectExpression)innerSource.QueryExpression, outerShaper, innerSource.ShaperExpression,
            joinPredicate, isToOneJoin: false, isPrunableJoin: false);

    /// <summary>
    ///     Adds the query expression of the given <see cref="ShapedQueryExpression" /> to table sources using INNER JOIN and combine shapers.
    /// </summary>
    /// <param name="innerSource">A <see cref="ShapedQueryExpression" /> to join with.</param>
    /// <param name="joinPredicate">A predicate to use for the join.</param>
    /// <param name="outerShaper">An expression for outer shaper.</param>
    /// <param name="toOneJoin">
    ///     Whether each outer row is guaranteed to match at most one inner row. When <see langword="true" />, inner identifiers
    ///     are not added (#29182).
    /// </param>
    /// <param name="prunableJoin">
    ///     Whether the join can be pruned if none of its columns are referenced. For INNER JOINs this requires both
    ///     a to-one guarantee and a required foreign key guaranteeing matching rows exist (#29182).
    /// </param>
    /// <returns>An expression which shapes the result of this join.</returns>
    public Expression AddInnerJoin(
        ShapedQueryExpression innerSource,
        SqlExpression joinPredicate,
        Expression outerShaper,
        bool toOneJoin = false,
        bool prunableJoin = false)
        => AddJoin(
            JoinType.InnerJoin, (SelectExpression)innerSource.QueryExpression, outerShaper, innerSource.ShaperExpression,
            joinPredicate, toOneJoin, prunableJoin);

    /// <summary>
    ///     Adds the query expression of the given <see cref="ShapedQueryExpression" /> to table sources using LEFT JOIN and combine shapers.
    /// </summary>
    /// <param name="innerSource">A <see cref="ShapedQueryExpression" /> to join with.</param>
    /// <param name="joinPredicate">A predicate to use for the join.</param>
    /// <param name="outerShaper">An expression for outer shaper.</param>
    /// <returns>An expression which shapes the result of this join.</returns>
    public Expression AddLeftJoin(
        ShapedQueryExpression innerSource,
        SqlExpression joinPredicate,
        Expression outerShaper)
        => AddJoin(
            JoinType.LeftJoin, (SelectExpression)innerSource.QueryExpression, outerShaper, innerSource.ShaperExpression,
            joinPredicate, isToOneJoin: false, isPrunableJoin: false);

    /// <summary>
    ///     Adds the query expression of the given <see cref="ShapedQueryExpression" /> to table sources using LEFT JOIN and combine shapers.
    /// </summary>
    /// <param name="innerSource">A <see cref="ShapedQueryExpression" /> to join with.</param>
    /// <param name="joinPredicate">A predicate to use for the join.</param>
    /// <param name="outerShaper">An expression for outer shaper.</param>
    /// <param name="toOneJoin">
    ///     Whether each outer row is guaranteed to match at most one inner row. When <see langword="true" />, inner identifiers
    ///     are not added.
    /// </param>
    /// <param name="prunableJoin">
    ///     Whether the join can be pruned if none of its columns are referenced (#29182).
    /// </param>
    /// <returns>An expression which shapes the result of this join.</returns>
    [EntityFrameworkInternal]
    public Expression AddLeftJoin(
        ShapedQueryExpression innerSource,
        SqlExpression joinPredicate,
        Expression outerShaper,
        bool toOneJoin,
        bool prunableJoin)
        => AddJoin(
            JoinType.LeftJoin, (SelectExpression)innerSource.QueryExpression, outerShaper, innerSource.ShaperExpression,
            joinPredicate, toOneJoin, prunableJoin);

    /// <summary>
    ///     Adds the query expression of the given <see cref="ShapedQueryExpression" /> to table sources using RIGHT JOIN and combine shapers.
    /// </summary>
    /// <param name="innerSource">A <see cref="ShapedQueryExpression" /> to join with.</param>
    /// <param name="joinPredicate">A predicate to use for the join.</param>
    /// <param name="outerShaper">An expression for outer shaper.</param>
    /// <returns>An expression which shapes the result of this join.</returns>
    public Expression AddRightJoin(
        ShapedQueryExpression innerSource,
        SqlExpression joinPredicate,
        Expression outerShaper)
        => AddJoin(
            JoinType.RightJoin, (SelectExpression)innerSource.QueryExpression, outerShaper, innerSource.ShaperExpression, joinPredicate);

    /// <summary>
    ///     Adds the query expression of the given <see cref="ShapedQueryExpression" /> to table sources using FULL JOIN and combine shapers.
    /// </summary>
    /// <param name="innerSource">A <see cref="ShapedQueryExpression" /> to join with.</param>
    /// <param name="joinPredicate">A predicate to use for the join.</param>
    /// <param name="outerShaper">An expression for outer shaper.</param>
    /// <returns>An expression which shapes the result of this join.</returns>
    public Expression AddFullJoin(
        ShapedQueryExpression innerSource,
        SqlExpression joinPredicate,
        Expression outerShaper)
        => AddJoin(
            JoinType.FullJoin, (SelectExpression)innerSource.QueryExpression, outerShaper, innerSource.ShaperExpression, joinPredicate);

    /// <summary>
    ///     Adds the query expression of the given <see cref="ShapedQueryExpression" /> to table sources using CROSS JOIN and combine shapers.
    /// </summary>
    /// <param name="innerSource">A <see cref="ShapedQueryExpression" /> to join with.</param>
    /// <param name="outerShaper">An expression for outer shaper.</param>
    /// <returns>An expression which shapes the result of this join.</returns>
    public Expression AddCrossJoin(
        ShapedQueryExpression innerSource,
        Expression outerShaper)
        => AddJoin(JoinType.CrossJoin, (SelectExpression)innerSource.QueryExpression, outerShaper, innerSource.ShaperExpression);

    /// <summary>
    ///     Adds the query expression of the given <see cref="ShapedQueryExpression" /> to table sources using CROSS APPLY and combine shapers.
    /// </summary>
    /// <param name="innerSource">A <see cref="ShapedQueryExpression" /> to join with.</param>
    /// <param name="outerShaper">An expression for outer shaper.</param>
    /// <returns>An expression which shapes the result of this join.</returns>
    public Expression AddCrossApply(
        ShapedQueryExpression innerSource,
        Expression outerShaper)
        => AddJoin(JoinType.CrossApply, (SelectExpression)innerSource.QueryExpression, outerShaper, innerSource.ShaperExpression);

    /// <summary>
    ///     Adds the query expression of the given <see cref="ShapedQueryExpression" /> to table sources using OUTER APPLY and combine shapers.
    /// </summary>
    /// <param name="innerSource">A <see cref="ShapedQueryExpression" /> to join with.</param>
    /// <param name="outerShaper">An expression for outer shaper.</param>
    /// <returns>An expression which shapes the result of this join.</returns>
    public Expression AddOuterApply(
        ShapedQueryExpression innerSource,
        Expression outerShaper)
        => AddJoin(JoinType.OuterApply, (SelectExpression)innerSource.QueryExpression, outerShaper, innerSource.ShaperExpression);

    /// <summary>
    ///     Pushes down the <see cref="SelectExpression" /> into a subquery.
    /// </summary>
    public void PushdownIntoSubquery()
        => PushdownIntoSubqueryInternal();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     Lowers a single-result subquery held as a client projection (e.g. the group element of
    ///     GroupBy(k).Select(g => g.First())) into this SelectExpression as a prunable to-one OUTER APPLY —
    ///     the same lowering ApplyProjection defers to the end of translation, but on demand, so that the
    ///     result can still be composed over (joined, re-projected) instead of failing with
    ///     "ProjectionBindingExpression could not be translated". The inner projections are appended to
    ///     `clientProjectionList` (the projection binder's working list, which replaces this
    ///     SelectExpression's projections once the binder completes) and the remapped inner shaper is returned.
    /// </remarks>
    [EntityFrameworkInternal]
    public Expression LowerSingleResultSubquery(
        ShapedQueryExpression shapedQueryExpression,
        List<Expression> clientProjectionList)
    {
        // A join is about to be added; contain any shape-altering state first, as ApplyProjection does.
        // Any expressions the projection binder has already collected reference the pre-pushdown
        // tables, so they must be remapped alongside this SelectExpression's own state.
        if (Limit != null
            || Offset != null
            || IsDistinct
            || GroupBy.Count > 0)
        {
            var remappingVisitor = PushdownIntoSubqueryInternal();
            for (var i = 0; i < clientProjectionList.Count; i++)
            {
                clientProjectionList[i] = remappingVisitor.Visit(clientProjectionList[i]);
            }
        }

        return LowerSingleResultSubqueryCore(
            shapedQueryExpression,
            (projection, _) =>
            {
                var existingIndex = clientProjectionList.FindIndex(e => e.Equals(projection));
                if (existingIndex == -1)
                {
                    clientProjectionList.Add(projection);
                    existingIndex = clientProjectionList.Count - 1;
                }

                return existingIndex;
            },
            new EntityShaperNullableMarkingExpressionVisitor());
    }

    // Shared core of the single-result (to-one) subquery lowering, used both by ApplyProjection
    // (deferred, at the end of translation) and by the projection binder through
    // LowerSingleResultSubquery (on demand, when the single result is composed over).
    // `addProjection` places one lowered projection (with its alias) into the caller's projection
    // list and returns its index there.
    private Expression LowerSingleResultSubqueryCore(
        ShapedQueryExpression shapedQueryExpression,
        Func<Expression, string?, int> addProjection,
        EntityShaperNullableMarkingExpressionVisitor entityShaperNullableMarkingExpressionVisitor)
    {
        var innerSelectExpression = (SelectExpression)shapedQueryExpression.QueryExpression;
        var innerShaperExpression = shapedQueryExpression.ShaperExpression;
        if (innerSelectExpression._clientProjections.Count == 0)
        {
            var mapping = innerSelectExpression.ConvertProjectionMappingToClientProjections(
                innerSelectExpression._projectionMapping);
            innerShaperExpression =
                new ProjectionMemberToIndexConvertingExpressionVisitor(innerSelectExpression, mapping)
                    .Visit(innerShaperExpression);
        }

        var innerExpression = RemoveConvert(innerShaperExpression);
        if (innerExpression is not (StructuralTypeShaperExpression or IncludeExpression))
        {
            var sentinelExpression = innerSelectExpression.Limit!;
            var sentinelNullableType = sentinelExpression.Type.MakeNullable();
            innerSelectExpression._clientProjections.Add(sentinelExpression);
            innerSelectExpression._aliasForClientProjections.Add(null);
            var dummyProjection = new ProjectionBindingExpression(
                innerSelectExpression, innerSelectExpression._clientProjections.Count - 1, sentinelNullableType);

            var defaultResult = shapedQueryExpression.ResultCardinality == ResultCardinality.SingleOrDefault
                ? (Expression)Default(innerShaperExpression.Type)
                : Block(
                    Throw(
                        New(
                            typeof(InvalidOperationException).GetConstructors()
                                .Single(ci =>
                                {
                                    var parameters = ci.GetParameters();
                                    return parameters.Length == 1
                                        && parameters[0].ParameterType == typeof(string);
                                }),
                            Constant(CoreStrings.SequenceContainsNoElements))),
                    Default(innerShaperExpression.Type));

            innerShaperExpression = Condition(
                Equal(dummyProjection, Default(sentinelNullableType)),
                defaultResult,
                innerShaperExpression);
        }

        // Single-result (to-one) joins never increase result cardinality, so the outer entity's
        // identifiers are already sufficient to uniquely identify rows. We don't need to add the
        // inner's identifiers to our own; doing so would cause unnecessary reference table JOINs,
        // ORDER BY columns, and projections in split collection queries (#29182).
        AddJoin(JoinType.OuterApply, ref innerSelectExpression, out _, isToOneJoin: true, isPrunableJoin: true);

        var indexMap = new int[innerSelectExpression._clientProjections.Count];
        for (var i = 0; i < innerSelectExpression._clientProjections.Count; i++)
        {
            indexMap[i] = addProjection(
                MakeNullable(innerSelectExpression._clientProjections[i], nullable: true),
                innerSelectExpression._aliasForClientProjections[i]);
        }

        innerShaperExpression = new ProjectionIndexRemappingExpressionVisitor(innerSelectExpression, this, indexMap)
            .Visit(innerShaperExpression);

        return entityShaperNullableMarkingExpressionVisitor.Visit(innerShaperExpression);

        static Expression RemoveConvert(Expression expression)
            => expression is UnaryExpression { NodeType: ExpressionType.Convert } unaryExpression
                ? RemoveConvert(unaryExpression.Operand)
                : expression;
    }

    /// <summary>
    ///     Pushes down the <see cref="SelectExpression" /> into a subquery.
    /// </summary>
    /// <param name="liftOrderings">Whether orderings on the query should be lifted out of the subquery.</param>
    private SqlRemappingVisitor PushdownIntoSubqueryInternal(bool liftOrderings = true)
    {
        // If there's just one table in the select being pushed down, bubble up that table's name as the subquery's alias.
        var subqueryAlias =
            _sqlAliasManager.GenerateTableAlias(_tables is [{ Alias: { } singleTableAlias }] ? singleTableAlias : "subquery");

        var subquery = new SelectExpression(
            subqueryAlias, _tables.ToList(), _groupBy.ToList(), projections: [], _orderings.ToList(), Annotations, _sqlAliasManager)
        {
            IsDistinct = IsDistinct,
            Predicate = Predicate,
            Having = Having,
            Offset = Offset,
            Limit = Limit,
            IsMutable = false
        };
        _tables.Clear();
        _groupBy.Clear();
        _orderings.Clear();
        IsDistinct = false;
        Predicate = null;
        Having = null;
        Offset = null;
        Limit = null;
        _preGroupByIdentifier = null;
        _groupIdentifier = null;

        _tables.Add(subquery);

        var projectionMap = new Dictionary<SqlExpression, ColumnExpression>(ReferenceEqualityComparer.Instance);

        if (_projection.Count > 0)
        {
            var projections = _projection.ToList();
            _projection.Clear();
            foreach (var projection in projections)
            {
                var outerColumn = subquery.GenerateOuterColumn(subqueryAlias, projection.Expression, projection.Alias);
                AddToProjection(outerColumn, null);
                projectionMap[projection.Expression] = outerColumn;
            }
        }

        var nestedQueryInProjection = false;
        // Projection would be present for client eval case
        if (_clientProjections.Count > 0)
        {
            for (var i = 0; i < _clientProjections.Count; i++)
            {
                var item = _clientProjections[i];
                // If item's value is ConstantExpression then projection has already been applied
                if (item is ConstantExpression)
                {
                    break;
                }

                switch (item)
                {
                    case StructuralTypeProjectionExpression projection:
                        _clientProjections[i] = LiftStructuralProjectionFromSubquery(projection, subquery, subqueryAlias, projectionMap);
                        break;

                    case JsonQueryExpression jsonQueryExpression:
                        _clientProjections[i] = LiftJsonQueryFromSubquery(jsonQueryExpression, subquery, subqueryAlias, projectionMap);
                        break;

                    case SqlExpression sqlExpression:
                        var alias = _aliasForClientProjections[i];
                        var outerColumn = subquery.GenerateOuterColumn(subqueryAlias, sqlExpression, alias);
                        projectionMap[sqlExpression] = outerColumn;
                        _clientProjections[i] = outerColumn;
                        _aliasForClientProjections[i] = null;
                        break;

                    default:
                        nestedQueryInProjection = true;
                        break;
                }
            }
        }
        else
        {
            foreach (var (projectionMember, expression) in _projectionMapping.ToList())
            {
                // If projectionMapping's value is ConstantExpression then projection has already been applied
                if (expression is ConstantExpression)
                {
                    break;
                }

                switch (expression)
                {
                    case StructuralTypeProjectionExpression projection:
                        _projectionMapping[projectionMember] = LiftStructuralProjectionFromSubquery(projection, subquery, subqueryAlias, projectionMap);
                        break;

                    case JsonQueryExpression jsonQueryExpression:
                        _projectionMapping[projectionMember] = LiftJsonQueryFromSubquery(jsonQueryExpression, subquery, subqueryAlias, projectionMap);
                        break;

                    case SqlExpression innerColumn:
                        var outerColumn = subquery.GenerateOuterColumn(subqueryAlias, innerColumn, GetProjectionAlias(projectionMember));
                        projectionMap[innerColumn] = outerColumn;
                        _projectionMapping[projectionMember] = outerColumn;
                        break;

                    default:
                        throw new UnreachableException(
                            $"Unknown expression type '{expression.GetType().Name}' in projection mapping when pushing down");
                }
            }
        }

        if (subquery._groupBy.Count > 0
            && !subquery.IsDistinct)
        {
            foreach (var key in subquery._groupBy)
            {
                // Grouping sets are a grouping specification rather than a value, and can't be projected.
                if (key is not GroupingSetsExpression)
                {
                    projectionMap[key] = subquery.GenerateOuterColumn(subqueryAlias, key);
                }
            }
        }

        var identifiers = _identifier.ToList();
        _identifier.Clear();
        foreach (var (column, comparer) in identifiers)
        {
            // Invariant, identifier should not contain term which cannot be projected out.
            if (!projectionMap.TryGetValue(column, out var outerColumn))
            {
                outerColumn = subquery.GenerateOuterColumn(subqueryAlias, column);
            }

            _identifier.Add((outerColumn, Comparer: comparer));
        }

        var childIdentifiers = _childIdentifiers.ToList();
        _childIdentifiers.Clear();
        foreach (var (column, comparer) in childIdentifiers)
        {
            // Invariant, identifier should not contain term which cannot be projected out.
            if (!projectionMap.TryGetValue(column, out var outerColumn))
            {
                outerColumn = subquery.GenerateOuterColumn(subqueryAlias, column);
            }

            _childIdentifiers.Add((outerColumn, Comparer: comparer));
        }

        foreach (var ordering in subquery._orderings)
        {
            var orderingExpression = ordering.Expression;
            if (liftOrderings && projectionMap.TryGetValue(orderingExpression, out var outerColumn))
            {
                _orderings.Add(ordering.Update(outerColumn));
            }
            else if (liftOrderings
                     && ((!IsDistinct
                             && GroupBy.Count == 0)
                         || GroupBy.Contains(orderingExpression)))
            {
                _orderings.Add(
                    ordering.Update(
                        subquery.GenerateOuterColumn(subqueryAlias, orderingExpression)));
            }
            else
            {
                _orderings.Clear();
                break;
            }
        }

        if (subquery.Offset == null
            && subquery.Limit == null)
        {
            subquery.ClearOrdering();
        }

        var sqlRemappingVisitor = new SqlRemappingVisitor(projectionMap, subquery, subqueryAlias);

        if (nestedQueryInProjection)
        {
            for (var i = 0; i < _clientProjections.Count; i++)
            {
                if (_clientProjections[i] is ShapedQueryExpression shapedQueryExpression)
                {
                    _clientProjections[i] = shapedQueryExpression.UpdateQueryExpression(
                        sqlRemappingVisitor.Remap((SelectExpression)shapedQueryExpression.QueryExpression));
                }
            }
        }

        return sqlRemappingVisitor;
    }

    private static StructuralTypeProjectionExpression LiftStructuralProjectionFromSubquery(
        StructuralTypeProjectionExpression projection,
        SelectExpression subquery,
        string subqueryAlias,
        Dictionary<SqlExpression, ColumnExpression>? projectionMap)
    {
        var propertyExpressions = new Dictionary<IProperty, ColumnExpression>();
        var complexPropertyCache = new Dictionary<IComplexProperty, Expression>();

        foreach (var property in projection.StructuralType.GetPropertiesInHierarchy())
        {
            // json entity projection (i.e. JSON entity that was transformed into query root) may have synthesized keys
            // but they don't correspond to any columns - we need to skip those
            if (projection is { StructuralType: IEntityType entityType }
                && entityType.IsMappedToJson()
                && property.IsOrdinalKeyProperty())
            {
                continue;
            }

            var innerColumn = projection.BindProperty(property);
            var outerColumn = subquery.GenerateOuterColumn(subqueryAlias, innerColumn);

            projectionMap?[innerColumn] = outerColumn;
            propertyExpressions[property] = outerColumn;
        }

        foreach (var complexProperty in GetAllComplexPropertiesInHierarchy(projection.StructuralType))
        {
            switch (projection.BindComplexProperty(complexProperty))
            {
                // Non-JSON complex type - table splitting
                case StructuralTypeShaperExpression { ValueBufferExpression: StructuralTypeProjectionExpression p } shaper:
                    complexPropertyCache[complexProperty] = shaper.Update(LiftStructuralProjectionFromSubquery(p, subquery, subqueryAlias, projectionMap));
                    continue;

                // JSON complex type (non-collection)
                case StructuralTypeShaperExpression { ValueBufferExpression: JsonQueryExpression jsonQuery } shaper:
                    complexPropertyCache[complexProperty] = shaper.Update(LiftJsonQueryFromSubquery(jsonQuery, subquery, subqueryAlias, projectionMap));
                    continue;

                // JSON complex type (collection)
                case CollectionResultExpression { QueryExpression: JsonQueryExpression jsonQuery } shaper:
                    complexPropertyCache[complexProperty] = shaper.Update(LiftJsonQueryFromSubquery(jsonQuery, subquery, subqueryAlias, projectionMap));
                    continue;

                default:
                    throw new UnreachableException(
                        "Unexpected complex property binding when lifting structural projection from subquery.");
            }
        }

        ColumnExpression? discriminatorExpression = null;
        if (projection.DiscriminatorExpression != null)
        {
            discriminatorExpression = subquery.GenerateOuterColumn(
                subqueryAlias, projection.DiscriminatorExpression, DiscriminatorColumnAlias);
            projectionMap?[projection.DiscriminatorExpression] = discriminatorExpression;
        }

        var newEntityProjection = new StructuralTypeProjectionExpression(
            projection.StructuralType, propertyExpressions, complexPropertyCache, projection.IsNullable, discriminatorExpression,
            projection.TableMap);

        if (projection.StructuralType is IEntityType entityType2)
        {
            // Also lift nested entity projections
            foreach (var navigation in entityType2
                         .GetAllBaseTypes().Concat(entityType2.GetDerivedTypesInclusive())
                         .SelectMany(t => t.GetDeclaredNavigations()))
            {
                var boundEntityShaperExpression = projection.BindNavigation(navigation);
                if (boundEntityShaperExpression != null)
                {
                    Expression newValueBufferExpression =
                        boundEntityShaperExpression.ValueBufferExpression is StructuralTypeProjectionExpression innerEntityProjection
                            ? LiftStructuralProjectionFromSubquery(innerEntityProjection, subquery, subqueryAlias, projectionMap)
                            : LiftJsonQueryFromSubquery(
                                (JsonQueryExpression)boundEntityShaperExpression.ValueBufferExpression, subquery, subqueryAlias, projectionMap);

                    boundEntityShaperExpression = boundEntityShaperExpression.Update(newValueBufferExpression);
                    newEntityProjection.AddNavigationBinding(navigation, boundEntityShaperExpression);
                }
            }
        }

        return newEntityProjection;
    }

    private static JsonQueryExpression LiftJsonQueryFromSubquery(
        JsonQueryExpression jsonQueryExpression,
        SelectExpression subquery,
        string subqueryAlias,
        Dictionary<SqlExpression, ColumnExpression>? projectionMap)
    {
        var jsonScalarExpression = new JsonScalarExpression(
            jsonQueryExpression.JsonColumn,
            jsonQueryExpression.Path,
            jsonQueryExpression.JsonColumn.TypeMapping!.ClrType,
            jsonQueryExpression.JsonColumn.TypeMapping,
            jsonQueryExpression.IsNullable);

        // The JsonColumn always represents the containing JSON column, so flow its model column through the pushdown even
        // though the projection itself is a JsonScalarExpression (which has no model column of its own).
        var newJsonColumn = subquery.GenerateOuterColumn(
            subqueryAlias, jsonScalarExpression, column: jsonQueryExpression.JsonColumn.Column);

        Dictionary<IProperty, ColumnExpression>? newKeyPropertyMap = null;

        if (jsonQueryExpression.KeyPropertyMap is not null)
        {
            newKeyPropertyMap = [];
            var keyProperties = jsonQueryExpression.KeyPropertyMap.Keys.ToList();
            for (var i = 0; i < keyProperties.Count; i++)
            {
                var keyProperty = keyProperties[i];
                var innerColumn = jsonQueryExpression.BindProperty(keyProperty);
                var outerColumn = subquery.GenerateOuterColumn(subqueryAlias, innerColumn);
                projectionMap?[innerColumn] = outerColumn;
                newKeyPropertyMap[keyProperty] = outerColumn;
            }
        }

        // clear up the json path - we start from empty path after pushdown
        return new JsonQueryExpression(
            jsonQueryExpression.StructuralType,
            newJsonColumn,
            newKeyPropertyMap,
            jsonQueryExpression.Type,
            jsonQueryExpression.IsCollection);
    }

    /// <summary>
    ///     Checks whether this <see cref="SelectExpression" /> represents a <see cref="FromSqlExpression" /> which is not composed upon.
    /// </summary>
    /// <returns>A bool value indicating a non-composed <see cref="FromSqlExpression" />.</returns>
    public bool IsNonComposedFromSql()
        => Limit == null
            && Offset == null
            && !IsDistinct
            && Predicate == null
            && GroupBy.Count == 0
            && Having == null
            && Orderings.Count == 0
            && Tables is [FromSqlExpression fromSql]
            && Projection.All(pe => pe.Expression is ColumnExpression column
                && string.Equals(fromSql.Alias, column.TableAlias, StringComparison.OrdinalIgnoreCase))
            && _projectionMapping.TryGetValue(new ProjectionMember(), out var mapping)
            && mapping.Type == (fromSql.Table == null ? typeof(int) : typeof(Dictionary<IPropertyBase, int>));

    /// <summary>
    ///     Prepares the <see cref="SelectExpression" /> to apply aggregate operation over it.
    /// </summary>
    public void PrepareForAggregate(bool liftOrderings = true)
    {
        if (IsDistinct
            || Limit != null
            || Offset != null
            || _groupBy.Count > 0)
        {
            PushdownIntoSubqueryInternal(liftOrderings);
        }
    }

    // TODO: Remove
    /// <summary>
    ///     Creates a <see cref="ColumnExpression" /> that references a table on this <see cref="SelectExpression" />.
    /// </summary>
    /// <param name="tableExpression">The table expression referenced by the column.</param>
    /// <param name="columnName">The column name.</param>
    /// <param name="type">The column CLR type.</param>
    /// <param name="typeMapping">The column's type mapping.</param>
    /// <param name="columnNullable">Whether the column is nullable.</param>
    public ColumnExpression CreateColumnExpression(
        TableExpressionBase tableExpression,
        string columnName,
        Type type,
        RelationalTypeMapping? typeMapping,
        bool? columnNullable = null)
        => new(
            columnName,
            tableExpression.GetRequiredAlias(),
            type.UnwrapNullableType(),
            typeMapping,
            columnNullable ?? type.IsNullableType());

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public SelectExpression Clone()
    {
        _cloningExpressionVisitor ??= new CloningExpressionVisitor(_sqlAliasManager);

        return (SelectExpression)_cloningExpressionVisitor.Visit(this);
    }

    /// <inheritdoc />
    public override TableExpressionBase Clone(string? alias, ExpressionVisitor cloningExpressionVisitor)
        => Clone(alias, cloningExpressionVisitor, cloneClientProjections: true);

    private TableExpressionBase Clone(string? alias, ExpressionVisitor cloningExpressionVisitor, bool cloneClientProjections)
    {
        var newTables = _tables.Select(cloningExpressionVisitor.Visit).ToList<TableExpressionBase>();
        var tpcTablesMap = _tables.Select(TableExpressionExtensions.UnwrapJoin).Zip(newTables.Select(TableExpressionExtensions.UnwrapJoin))
            .Where(e => e.First is TpcTablesExpression)
            .ToDictionary(e => (TpcTablesExpression)e.First, e => (TpcTablesExpression)e.Second);

        var newProjectionMappings = new Dictionary<ProjectionMember, Expression>(_projectionMapping.Count);
        foreach (var (projectionMember, value) in _projectionMapping)
        {
            newProjectionMappings[projectionMember] = cloningExpressionVisitor.Visit(value);
        }

        var newClientProjections = cloneClientProjections
            ? _clientProjections.Select(p => cloningExpressionVisitor.Visit(p)).ToList()
            : [];

        var newProjections = _projection.Select(cloningExpressionVisitor.Visit).ToList<ProjectionExpression>();

        var predicate = (SqlExpression?)cloningExpressionVisitor.Visit(Predicate);
        var newGroupBy = _groupBy.Select(cloningExpressionVisitor.Visit)
            .Where(e => e is not (SqlConstantExpression or SqlParameterExpression))
            .ToList<SqlExpression>();
        var havingExpression = (SqlExpression?)cloningExpressionVisitor.Visit(Having);
        var newOrderings = _orderings.Select(cloningExpressionVisitor.Visit).ToList<OrderingExpression>();
        var offset = (SqlExpression?)cloningExpressionVisitor.Visit(Offset);
        var limit = (SqlExpression?)cloningExpressionVisitor.Visit(Limit);

        var newSelectExpression = new SelectExpression(
            alias, newTables, predicate, newGroupBy, havingExpression, newProjections, IsDistinct, newOrderings, offset, limit,
            Tags, Annotations, _sqlAliasManager, IsMutable)
        {
            _projectionMapping = newProjectionMappings,
            _clientProjections = newClientProjections,
        };

        foreach (var (column, comparer) in _identifier)
        {
            newSelectExpression._identifier.Add(((ColumnExpression)cloningExpressionVisitor.Visit(column), comparer));
        }

        foreach (var (column, comparer) in _childIdentifiers)
        {
            newSelectExpression._childIdentifiers.Add(((ColumnExpression)cloningExpressionVisitor.Visit(column), comparer));
        }

        return newSelectExpression;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    // TODO: Look into TPC handling and possibly clean this up, #32873
    [EntityFrameworkInternal]
    public SelectExpression RemoveTpcTableExpression()
        => (SelectExpression)new TpcTableExpressionRemovingExpressionVisitor(_sqlAliasManager).Visit(this);

    private Dictionary<ProjectionMember, int> ConvertProjectionMappingToClientProjections(
        Dictionary<ProjectionMember, Expression> projectionMapping,
        bool makeNullable = false,
        ColumnExpression? markerColumn = null,
        HashSet<string>? localTableAliases = null)
    {
        var mapping = new Dictionary<ProjectionMember, int>();
        var typeProjectionCache = new Dictionary<StructuralTypeProjectionExpression, int>(ReferenceEqualityComparer.Instance);
        foreach (var projection in projectionMapping)
        {
            var projectionMember = projection.Key;
            var projectionToAdd = projection.Value;

            if (projectionToAdd is StructuralTypeProjectionExpression typeProjection)
            {
                if (!typeProjectionCache.TryGetValue(typeProjection, out var value))
                {
                    var entityProjectionToCache = typeProjection;
                    if (makeNullable)
                    {
                        typeProjection = typeProjection.MakeNullable();
                    }

                    _clientProjections.Add(typeProjection);
                    _aliasForClientProjections.Add(null);
                    value = _clientProjections.Count - 1;
                    typeProjectionCache[entityProjectionToCache] = value;
                }

                mapping[projectionMember] = value;
            }
            else
            {
                projectionToAdd = MakeNullable(projectionToAdd, makeNullable, markerColumn, localTableAliases);
                var existingIndex = _clientProjections.FindIndex(e => e.Equals(projectionToAdd));
                if (existingIndex == -1)
                {
                    _clientProjections.Add(projectionToAdd);
                    _aliasForClientProjections.Add(GetProjectionAlias(projectionMember));
                    existingIndex = _clientProjections.Count - 1;
                }

                mapping[projectionMember] = existingIndex;
            }
        }

        projectionMapping.Clear();

        return mapping;
    }

    private static ColumnExpression? FindNonNullableMarkerColumn(SelectExpression select)
    {
        foreach (var (column, _) in select._identifier)
        {
            if (!column.IsNullable)
            {
                return column;
            }
        }

        foreach (var tableBase in select._tables)
        {
            var unwrapped = tableBase is JoinExpressionBase join ? join.Table : tableBase;
            if (unwrapped is TableExpression tableExpression)
            {
                foreach (var column in tableExpression.Table.Columns)
                {
                    if (!column.IsNullable)
                    {
                        return new ColumnExpression(
                            column.Name,
                            tableExpression.Alias,
                            column,
                            column.ProviderClrType,
                            column.StoreTypeMapping,
                            nullable: false);
                    }
                }
            }
        }

        return null;
    }

    private static HashSet<string> GetTableAliases(IReadOnlyList<TableExpressionBase> tables, int count)
    {
        var aliases = new HashSet<string>();
        for (var i = 0; i < count; i++)
        {
            var table = tables[i] is JoinExpressionBase join ? join.Table : tables[i];
            if (table.Alias is not null)
            {
                aliases.Add(table.Alias);
            }
        }

        return aliases;
    }

    private static SqlExpression MakeNullable(
        SqlExpression expression,
        bool nullable,
        ColumnExpression? markerColumn = null,
        HashSet<string>? localTableAliases = null)
    {
        if (!nullable)
        {
            return expression;
        }

        if (expression is ColumnExpression column)
        {
            if (localTableAliases is null || localTableAliases.Contains(column.TableAlias))
            {
                return column.MakeNullable();
            }
        }

        if (markerColumn is not null && expression is not SqlConstantExpression { Value: null })
        {
            return new CaseExpression(
                [
                    new CaseWhenClause(
                        new SqlUnaryExpression(
                            ExpressionType.NotEqual,
                            markerColumn.MakeNullable(),
                            typeof(bool),
                            typeMapping: null),
                        expression)
                ],
                elseResult: null);
        }

        return expression;
    }

    private static Expression MakeNullable(
        Expression expression,
        bool nullable,
        ColumnExpression? markerColumn = null,
        HashSet<string>? localTableAliases = null)
        => nullable
            ? expression switch
            {
                StructuralTypeProjectionExpression projection => projection.MakeNullable(),
                JsonQueryExpression jsonQueryExpression => jsonQueryExpression.MakeNullable(),
                SqlExpression sqlExpression => MakeNullable(sqlExpression, nullable: true, markerColumn, localTableAliases),
                _ => expression
            }
            : expression;

    private static IEnumerable<IComplexProperty> GetAllComplexPropertiesInHierarchy(ITypeBase structuralType)
        => structuralType switch
        {
            IEntityType entityType => entityType.GetAllBaseTypes().Concat(entityType.GetDerivedTypesInclusive())
                .SelectMany(t => t.GetDeclaredComplexProperties()),
            IComplexType complexType => complexType.GetDeclaredComplexProperties(),
            _ => throw new UnreachableException("Unexpected structural type.")
        };

    private static ColumnExpression CreateColumnExpression(
        IProperty property,
        ITableBase table,
        string tableAlias,
        bool nullable)
        => CreateColumnExpression(property, table.FindColumn(property)!, tableAlias, nullable);

    private static ColumnExpression CreateColumnExpression(
        IProperty property,
        IColumnBase column,
        string tableAlias,
        bool nullable)
        => new(
            column.Name,
            tableAlias,
            column,
            property.ClrType.UnwrapNullableType(),
            column.PropertyMappings.First(m => m.Property == property).TypeMapping,
            nullable || column.IsNullable);

    private static ColumnExpression CreateColumnExpression(
        ProjectionExpression subqueryProjection,
        string tableAlias,
        IColumnBase? column = null)
        => new(
            subqueryProjection.Alias,
            tableAlias,
            // The referenced model column is the projected column's own model column, if any. JSON container columns are an
            // exception: their JsonScalarExpression projection has no model column of its own, so callers lifting a JSON
            // container (e.g. LiftJsonQueryFromSubquery) pass the containing column explicitly to preserve it across the subquery.
            column: column ?? (subqueryProjection.Expression as ColumnExpression)?.Column,
            subqueryProjection.Type,
            subqueryProjection.Expression.TypeMapping!,
            nullable: subqueryProjection.Expression switch
            {
                ColumnExpression c => c.IsNullable,
                SqlConstantExpression c => c.Value is null,
                JsonScalarExpression j => j.IsNullable,
                _ => true
            });

    private ColumnExpression GenerateOuterColumn(
        string tableAlias,
        SqlExpression projection,
        string? columnAlias = null,
        IColumnBase? column = null)
    {
        // TODO: Add check if we can add projection in subquery to generate out column
        // Subquery having Distinct or GroupBy can block it.
        var index = AddToProjection(projection, columnAlias);

        return CreateColumnExpression(_projection[index], tableAlias, column);
    }

    /// <inheritdoc />
    protected override Expression VisitChildren(ExpressionVisitor visitor)
    {
        if (IsMutable)
        {
            VisitList(_tables, inPlace: true, out _);

            // If projection is not populated then we need to treat this as mutable object since it is not final yet.
            if (_clientProjections.Count > 0)
            {
                VisitList(_clientProjections, inPlace: true, out _);
            }
            else
            {
                var projectionMapping = new Dictionary<ProjectionMember, Expression>();
                foreach (var (projectionMember, expression) in _projectionMapping)
                {
                    var newProjection = visitor.Visit(expression);

                    projectionMapping[projectionMember] = newProjection;
                }

                _projectionMapping = projectionMapping;
            }

            Predicate = (SqlExpression?)visitor.Visit(Predicate);

            var newGroupBy = _groupBy;
            for (var i = 0; i < _groupBy.Count; i++)
            {
                var groupingKey = _groupBy[i];
                var newGroupingKey = (SqlExpression)visitor.Visit(groupingKey);
                if (newGroupingKey != groupingKey
                    || newGroupingKey is SqlConstantExpression
                    || newGroupingKey is SqlParameterExpression)
                {
                    if (newGroupBy == _groupBy)
                    {
                        newGroupBy = [with(_groupBy.Count)];
                        for (var j = 0; j < i; j++)
                        {
                            newGroupBy.Add(_groupBy[j]);
                        }
                    }
                }

                if (newGroupBy != _groupBy
                    && newGroupingKey is not (SqlConstantExpression or SqlParameterExpression))
                {
                    newGroupBy.Add(newGroupingKey);
                }
            }

            if (newGroupBy != _groupBy)
            {
                _groupBy.Clear();
                _groupBy.AddRange(newGroupBy);
            }

            Having = (SqlExpression?)visitor.Visit(Having);

            VisitList(_orderings, inPlace: true, out _);

            Offset = (SqlExpression?)visitor.Visit(Offset);
            Limit = (SqlExpression?)visitor.Visit(Limit);

            var identifier = VisitList(_identifier.Select(e => e.Column).ToList(), inPlace: true, out _)
                .Zip(_identifier, (a, b) => (a, b.Comparer))
                .ToList();
            _identifier.Clear();
            _identifier.AddRange(identifier);

            var childIdentifier = VisitList(_childIdentifiers.Select(e => e.Column).ToList(), inPlace: true, out _)
                .Zip(_childIdentifiers, (a, b) => (a, b.Comparer))
                .ToList();
            _childIdentifiers.Clear();
            _childIdentifiers.AddRange(childIdentifier);

            return this;
        }
        else
        {
            var changed = false;

            var newTables = VisitList(_tables, inPlace: false, out var tablesChanged);
            changed |= tablesChanged;

            // If projection is populated then
            // Either this SelectExpression is not bound to a shaped query expression
            // Or it is post-translation phase where it will update the shaped query expression
            // So we will treat it as immutable
            var newProjections = VisitList(_projection, inPlace: false, out var projectionChanged);
            changed |= projectionChanged;

            // We don't need to visit _clientProjection/_projectionMapping here
            // because once projection is populated both of them contains expressions for client binding rather than a server query.

            var predicate = (SqlExpression?)visitor.Visit(Predicate);
            changed |= predicate != Predicate;

            var newGroupBy = _groupBy;
            for (var i = 0; i < _groupBy.Count; i++)
            {
                var groupingKey = _groupBy[i];
                var newGroupingKey = (SqlExpression)visitor.Visit(groupingKey);
                if (newGroupingKey != groupingKey
                    || newGroupingKey is SqlConstantExpression
                    || newGroupingKey is SqlParameterExpression)
                {
                    if (newGroupBy == _groupBy)
                    {
                        newGroupBy = [with(_groupBy.Count)];
                        for (var j = 0; j < i; j++)
                        {
                            newGroupBy.Add(_groupBy[j]);
                        }
                    }

                    changed = true;
                }

                if (newGroupBy != _groupBy
                    && newGroupingKey is not (SqlConstantExpression or SqlParameterExpression))
                {
                    newGroupBy.Add(newGroupingKey);
                }
            }

            var havingExpression = (SqlExpression?)visitor.Visit(Having);
            changed |= havingExpression != Having;

            var newOrderings = VisitList(_orderings, inPlace: false, out var orderingChanged);
            changed |= orderingChanged;

            var offset = (SqlExpression?)visitor.Visit(Offset);
            changed |= offset != Offset;

            var limit = (SqlExpression?)visitor.Visit(Limit);
            changed |= limit != Limit;

            var identifier = VisitList(_identifier.Select(e => e.Column).ToList(), inPlace: false, out var identifierChanged);
            changed |= identifierChanged;

            var childIdentifier = VisitList(
                _childIdentifiers.Select(e => e.Column).ToList(), inPlace: false, out var childIdentifierChanged);
            changed |= childIdentifierChanged;

            if (changed)
            {
                var newSelectExpression = new SelectExpression(
                    Alias, newTables, predicate, newGroupBy, havingExpression, newProjections, IsDistinct, newOrderings, offset,
                    limit, _sqlAliasManager, (IReadOnlySet<string>)Tags, Annotations)
                {
                    _clientProjections = _clientProjections,
                    _projectionMapping = _projectionMapping
                };

                newSelectExpression._identifier.AddRange(identifier.Zip(_identifier).Select(e => (e.First, e.Second.Comparer)));
                newSelectExpression._childIdentifiers.AddRange(
                    childIdentifier.Zip(_childIdentifiers).Select(e => (e.First, e.Second.Comparer)));

                return newSelectExpression;
            }

            return this;
        }

        List<T> VisitList<T>(List<T> list, bool inPlace, out bool changed)
            where T : Expression
        {
            changed = false;
            var newList = list;
            for (var i = 0; i < list.Count; i++)
            {
                var item = list[i];
                var newItem = item is ShapedQueryExpression shapedQueryExpression
                    ? shapedQueryExpression.UpdateQueryExpression(visitor.Visit(shapedQueryExpression.QueryExpression))
                    : visitor.Visit(item);
                if (newItem != item
                    && newList == list)
                {
                    newList = new List<T>(list.Count);
                    for (var j = 0; j < i; j++)
                    {
                        newList.Add(list[j]);
                    }

                    changed = true;
                }

                if (newList != list)
                {
                    newList.Add((T)newItem);
                }
            }

            if (inPlace
                && changed)
            {
                list.Clear();
                list.AddRange(newList);

                return list;
            }

            return newList;
        }
    }

    /// <summary>
    ///     Creates a new expression that is like this one, but using the supplied children. If all of the children are the same, it will
    ///     return this expression.
    /// </summary>
    /// <param name="tables">The <see cref="Tables" /> property of the result.</param>
    /// <param name="predicate">The <see cref="Predicate" /> property of the result.</param>
    /// <param name="groupBy">The <see cref="GroupBy" /> property of the result.</param>
    /// <param name="having">The <see cref="Having" /> property of the result.</param>
    /// <param name="projections">The <see cref="Projection" /> property of the result.</param>
    /// <param name="orderings">The <see cref="Orderings" /> property of the result.</param>
    /// <param name="offset">The <see cref="Offset" /> property of the result.</param>
    /// <param name="limit">The <see cref="Limit" /> property of the result.</param>
    /// <returns>This expression if no children changed, or an expression with the updated children.</returns>
    // This does not take internal states since when using this method SelectExpression should be finalized
    public SelectExpression Update(
        IReadOnlyList<TableExpressionBase> tables,
        SqlExpression? predicate,
        IReadOnlyList<SqlExpression> groupBy,
        SqlExpression? having,
        IReadOnlyList<ProjectionExpression> projections,
        IReadOnlyList<OrderingExpression> orderings,
        SqlExpression? offset,
        SqlExpression? limit)
    {
        if (IsMutable)
        {
            throw new InvalidOperationException(RelationalStrings.SelectExpressionUpdateNotSupportedWhileMutable);
        }

        if (projections == Projection
            && tables == Tables
            && predicate == Predicate
            && groupBy == GroupBy
            && having == Having
            && orderings == Orderings
            && offset == Offset
            && limit == Limit)
        {
            return this;
        }

        if (predicate is SqlConstantExpression { Value: true })
        {
            predicate = null;
        }

        if (having is SqlConstantExpression { Value: true })
        {
            having = null;
        }

        var projectionMapping = new Dictionary<ProjectionMember, Expression>();
        foreach (var (projectionMember, expression) in _projectionMapping)
        {
            projectionMapping[projectionMember] = expression;
        }

        var newSelectExpression = new SelectExpression(
            Alias, tables, predicate, groupBy, having, projections, IsDistinct, orderings, offset, limit,
            _sqlAliasManager, (IReadOnlySet<string>)Tags, Annotations)
        {
            _projectionMapping = projectionMapping,
            _clientProjections = _clientProjections.ToList()
        };

        // We don't copy identifiers because when we are doing reconstruction so projection is already applied.
        // Update method should not be used pre-projection application. There are other methods to change SelectExpression.

        return newSelectExpression;
    }

    /// <inheritdoc />
    protected override SelectExpression WithAnnotations(IReadOnlyDictionary<string, IAnnotation> annotations)
        => throw new UnreachableException("inconceivable");

    /// <inheritdoc />
    public override SelectExpression WithAlias(string newAlias)
    {
        Check.DebugAssert(!IsMutable, "Can't change alias on mutable SelectExpression");

        return new SelectExpression(
            newAlias, _tables, Predicate, _groupBy, Having, _projection, IsDistinct, _orderings, Offset, Limit, Tags,
            Annotations, _sqlAliasManager, isMutable: false)
        {
            _projectionMapping = _projectionMapping,
            _clientProjections = _clientProjections.ToList(),
        };
    }

    /// <inheritdoc />
    public override Expression Quote()
        => New(
            _quotingConstructor ??= typeof(SelectExpression).GetConstructor(
            [
                typeof(string), // alias
                typeof(IReadOnlyList<TableExpressionBase>), // tables
                typeof(SqlExpression), // predicate
                typeof(IReadOnlyList<SqlExpression>), // groupby
                typeof(SqlExpression), // having
                typeof(IReadOnlyList<ProjectionExpression>), // projections
                typeof(bool), // distinct
                typeof(IReadOnlyList<OrderingExpression>), // orderings
                typeof(SqlExpression), // offset
                typeof(SqlExpression), // limit
                typeof(SqlAliasManager), // SqlAliasManager
                typeof(IReadOnlySet<string>), // tags
                typeof(IReadOnlyDictionary<string, IAnnotation>) // annotations
            ])!,
            Constant(Alias, typeof(string)),
            NewArrayInit(
                typeof(TableExpressionBase),
                initializers: Tables.Select(t => t.Quote())),
            RelationalExpressionQuotingUtilities.QuoteOrNull(Predicate),
            NewArrayInit(typeof(SqlExpression), initializers: GroupBy.Select(g => g.Quote())),
            RelationalExpressionQuotingUtilities.QuoteOrNull(Having),
            NewArrayInit(typeof(ProjectionExpression), initializers: Projection.Select(p => p.Quote())),
            Constant(IsDistinct),
            NewArrayInit(typeof(OrderingExpression), initializers: Orderings.Select(o => o.Quote())),
            RelationalExpressionQuotingUtilities.QuoteOrNull(Offset),
            RelationalExpressionQuotingUtilities.QuoteOrNull(Limit),
            // TODO: SqlAliasManager is a required (non-nullable) parameter, but we'd need a complex liftable constant to make this work.
            // The correct solution here is for SelectExpression to not need SqlAliasManager at all - actual query code that requires it
            // should not live in SelectExpression, which should be a bare expression (#31049). In the meantime, setting null here means
            // that precompiled queries which e.g. need to perform a pushdown in the 2nd part of the query pipeline fail (see #35507).
            Constant(null, typeof(SqlAliasManager)),
            RelationalExpressionQuotingUtilities.QuoteTags(Tags),
            RelationalExpressionQuotingUtilities.QuoteAnnotations(Annotations));

    #region Print

    /// <inheritdoc />
    protected override void Print(ExpressionPrinter expressionPrinter)
    {
        PrintProjections(expressionPrinter);
        expressionPrinter.AppendLine();
        PrintSql(expressionPrinter);
    }

    private void PrintProjections(ExpressionPrinter expressionPrinter)
    {
        if (_clientProjections.Count > 0)
        {
            expressionPrinter.AppendLine("Client Projections:");
            using (expressionPrinter.Indent())
            {
                for (var i = 0; i < _clientProjections.Count; i++)
                {
                    expressionPrinter.AppendLine();
                    expressionPrinter.Append(i.ToString()).Append(" -> ");
                    expressionPrinter.Visit(_clientProjections[i]);
                }
            }
        }
        else if (_projectionMapping.Count > 0)
        {
            expressionPrinter.AppendLine("Projection Mapping:");
            using (expressionPrinter.Indent())
            {
                foreach (var (projectionMember, expression) in _projectionMapping)
                {
                    expressionPrinter.AppendLine();
                    expressionPrinter.Append(projectionMember.ToString()).Append(" -> ");
                    expressionPrinter.Visit(expression);
                }
            }
        }
    }

    private void PrintSql(ExpressionPrinter expressionPrinter, bool withTags = true)
    {
        if (withTags)
        {
            foreach (var tag in Tags)
            {
                expressionPrinter.Append($"-- {tag}");
            }
        }

        IDisposable? indent = null;

        if (Alias != null)
        {
            expressionPrinter.AppendLine("(");
            indent = expressionPrinter.Indent();
        }

        expressionPrinter.Append("SELECT ");

        if (IsDistinct)
        {
            expressionPrinter.Append("DISTINCT ");
        }

        if (Limit != null
            && Offset == null)
        {
            expressionPrinter.Append("TOP(");
            expressionPrinter.Visit(Limit);
            expressionPrinter.Append(") ");
        }

        if (Projection.Any())
        {
            expressionPrinter.VisitCollection(Projection);
        }
        else
        {
            expressionPrinter.Append("1");
        }

        if (Tables.Any())
        {
            expressionPrinter.AppendLine().Append("FROM ");

            expressionPrinter.VisitCollection(Tables, p => p.AppendLine());
        }

        if (Predicate != null)
        {
            expressionPrinter.AppendLine().Append("WHERE ");
            expressionPrinter.Visit(Predicate);
        }

        if (GroupBy.Any())
        {
            expressionPrinter.AppendLine().Append("GROUP BY ");
            expressionPrinter.VisitCollection(GroupBy);
        }

        if (Having != null)
        {
            expressionPrinter.AppendLine().Append("HAVING ");
            expressionPrinter.Visit(Having);
        }

        if (Orderings.Any())
        {
            expressionPrinter.AppendLine().Append("ORDER BY ");
            expressionPrinter.VisitCollection(Orderings);
        }

        if (Offset != null)
        {
            expressionPrinter.AppendLine().Append("OFFSET ");
            expressionPrinter.Visit(Offset);
            expressionPrinter.Append(" ROWS");

            if (Limit != null)
            {
                expressionPrinter.Append(" FETCH NEXT ");
                expressionPrinter.Visit(Limit);
                expressionPrinter.Append(" ROWS ONLY");
            }
        }

        PrintAnnotations(expressionPrinter);

        if (Alias != null)
        {
            indent?.Dispose();
            expressionPrinter.AppendLine().Append(") AS " + Alias);
        }
    }

    private string PrintShortSql()
    {
        var expressionPrinter = new ExpressionPrinter();
        PrintSql(expressionPrinter, withTags: false);
        return expressionPrinter.ToString();
    }

    /// <summary>
    ///     <para>
    ///         Expand this property in the debugger for a human-readable representation of this <see cref="SelectExpression" />.
    ///     </para>
    ///     <para>
    ///         Warning: Do not rely on the format of the debug strings.
    ///         They are designed for debugging only and may change arbitrarily between releases.
    ///     </para>
    /// </summary>
    [EntityFrameworkInternal]
    public string DebugView
        => this.Print();

    #endregion Print

    /// <inheritdoc />
    public override bool Equals(object? obj)
        => obj != null
            && (ReferenceEquals(this, obj)
                || (obj is SelectExpression selectExpression
                    && Equals(selectExpression)));

    // Note that we vary our Equals/GetHashCode logic based on whether the SelectExpression is mutable or not; in the former case we use
    // reference logic, whereas once the expression becomes immutable (after translation), we switch to value logic.
    // This isn't a good state of affairs (e.g. it's impossible to keep a SelectExpression - or any expression containing one - as a
    // dictionary key across the state change from mutable to immutable (we fortunately don't do that).
    private bool Equals(SelectExpression selectExpression)
        => IsMutable ? ReferenceEquals(this, selectExpression) : base.Equals(selectExpression) && Tables.SequenceEqual(selectExpression.Tables) && ((Predicate is null && selectExpression.Predicate is null) || (Predicate is not null && Predicate.Equals(selectExpression.Predicate))) && GroupBy.SequenceEqual(selectExpression.GroupBy) && ((Having is null && selectExpression.Having is null) || (Having is not null && Having.Equals(selectExpression.Having))) && Projection.SequenceEqual(selectExpression.Projection) && Orderings.SequenceEqual(selectExpression.Orderings) && ((Limit is null && selectExpression.Limit is null) || (Limit is not null && Limit.Equals(selectExpression.Limit))) && ((Offset is null && selectExpression.Offset is null) || (Offset is not null && Offset.Equals(selectExpression.Offset)));

    // ReSharper disable NonReadonlyMemberInGetHashCode
    /// <inheritdoc />
    public override int GetHashCode()
    {
        if (IsMutable)
        {
            return RuntimeHelpers.GetHashCode(this);
        }

        var hash = new HashCode();
        hash.Add(base.GetHashCode());

        foreach (var table in Tables)
        {
            hash.Add(table);
        }

        if (Predicate is not null)
        {
            hash.Add(Predicate);
        }

        foreach (var groupingKey in GroupBy)
        {
            hash.Add(groupingKey);
        }

        if (Having is not null)
        {
            hash.Add(Having);
        }

        foreach (var projection in Projection)
        {
            hash.Add(projection);
        }

        foreach (var ordering in Orderings)
        {
            hash.Add(ordering);
        }

        if (Limit is not null)
        {
            hash.Add(Limit);
        }

        if (Offset is not null)
        {
            hash.Add(Offset);
        }

        return hash.ToHashCode();
    }
    // ReSharper restore NonReadonlyMemberInGetHashCode
}
