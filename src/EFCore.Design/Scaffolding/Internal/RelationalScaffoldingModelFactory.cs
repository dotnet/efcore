// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore.Internal;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.Scaffolding.Metadata;
using Microsoft.EntityFrameworkCore.Scaffolding.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore.Scaffolding.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class RelationalScaffoldingModelFactory : IScaffoldingModelFactory
{
    internal const string NavigationNameUniquifyingPattern = "{0}Navigation";
    internal const string SelfReferencingPrincipalEndNavigationNamePattern = "Inverse{0}";

    private readonly IOperationReporter _reporter;
    private readonly ICandidateNamingService _candidateNamingService;
    private Dictionary<DatabaseTable, CSharpUniqueNamer<DatabaseColumn>> _columnNamers = null!;
    private ModelReverseEngineerOptions _options = null!;
    private readonly DatabaseTable _nullTable = new();
    private CSharpUniqueNamer<DatabaseTable> _tableNamer = null!;
    private CSharpUniqueNamer<DatabaseTable> _dbSetNamer = null!;
    private readonly HashSet<DatabaseColumn> _unmappedColumns = [];
    private readonly Dictionary<DatabaseColumn, Type> _foreignKeyClrTypes = [];
    private readonly HashSet<IReadOnlyForeignKey> _foreignKeysWithUnknownDeferrability = [];
    private readonly IPluralizer _pluralizer;
    private readonly ICSharpUtilities _cSharpUtilities;
    private readonly IScaffoldingTypeMapper _scaffoldingTypeMapper;
    private readonly IModelRuntimeInitializer _modelRuntimeInitializer;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public RelationalScaffoldingModelFactory(
        IOperationReporter reporter,
        ICandidateNamingService candidateNamingService,
        IPluralizer pluralizer,
        ICSharpUtilities cSharpUtilities,
        IScaffoldingTypeMapper scaffoldingTypeMapper,
        IModelRuntimeInitializer modelRuntimeInitializer)
    {
        _reporter = reporter;
        _candidateNamingService = candidateNamingService;
        _pluralizer = pluralizer;
        _cSharpUtilities = cSharpUtilities;
        _scaffoldingTypeMapper = scaffoldingTypeMapper;
        _modelRuntimeInitializer = modelRuntimeInitializer;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual IModel Create(DatabaseModel databaseModel, ModelReverseEngineerOptions options)
    {
        var modelBuilder = new ModelBuilder();

        _tableNamer = new CSharpUniqueNamer<DatabaseTable>(
            options.UseDatabaseNames
                ? (t => t.Name)
                : _candidateNamingService.GenerateCandidateIdentifier,
            _cSharpUtilities,
            options.NoPluralize
                ? null
                : _pluralizer.Singularize,
            caseSensitive: false);
        _dbSetNamer = new CSharpUniqueNamer<DatabaseTable>(
            options.UseDatabaseNames
                ? (t => t.Name)
                : _candidateNamingService.GenerateCandidateIdentifier,
            _cSharpUtilities,
            options.NoPluralize
                ? null
                : _pluralizer.Pluralize,
            caseSensitive: true);
        _columnNamers = [];
        _options = options;
        _foreignKeysWithUnknownDeferrability.Clear();

        VisitDatabaseModel(modelBuilder, databaseModel);

        return _modelRuntimeInitializer.Initialize((IModel)modelBuilder.Model, designTime: true);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual string GetEntityTypeName(DatabaseTable table)
        => _tableNamer.GetName(table);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual string GetDbSetName(DatabaseTable table)
        => _dbSetNamer.GetName(table);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual string GetPropertyName(DatabaseColumn column)
    {
        var table = column.Table ?? _nullTable;
        var usedNames = new List<string>();
        if (column.Table != null)
        {
            usedNames.Add(GetEntityTypeName(table));
        }

        if (!_columnNamers.ContainsKey(table))
        {
            if (_options.UseDatabaseNames)
            {
                _columnNamers.Add(
                    table,
                    new CSharpUniqueNamer<DatabaseColumn>(
                        c => c.Name,
                        usedNames,
                        _cSharpUtilities,
                        singularizePluralizer: null,
                        caseSensitive: true));
            }
            else
            {
                _columnNamers.Add(
                    table,
                    new CSharpUniqueNamer<DatabaseColumn>(
                        _candidateNamingService.GenerateCandidateIdentifier,
                        usedNames,
                        _cSharpUtilities,
                        singularizePluralizer: null,
                        caseSensitive: true));
            }
        }

        return _columnNamers[table].GetName(column);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual ModelBuilder VisitDatabaseModel(ModelBuilder modelBuilder, DatabaseModel databaseModel)
    {
        if (!string.IsNullOrEmpty(databaseModel.DefaultSchema))
        {
            modelBuilder.HasDefaultSchema(databaseModel.DefaultSchema);
        }

        if (!string.IsNullOrEmpty(databaseModel.DatabaseName))
        {
            modelBuilder.Model.SetDatabaseName(
                !_options.UseDatabaseNames && !string.IsNullOrEmpty(databaseModel.DatabaseName)
                    ? _candidateNamingService.GenerateCandidateIdentifier(databaseModel.DatabaseName)
                    : databaseModel.DatabaseName);
        }

        if (!string.IsNullOrEmpty(databaseModel.Collation))
        {
            modelBuilder.UseCollation(databaseModel.Collation);
        }

        ResolveForeignKeyColumnTypes(databaseModel);

        VisitSequences(modelBuilder, databaseModel.Sequences);
        VisitTables(modelBuilder, databaseModel.Tables);
        VisitForeignKeys(modelBuilder, databaseModel.Tables.SelectMany(table => table.ForeignKeys).ToList());

        modelBuilder.Model.AddAnnotations(
            databaseModel.GetAnnotations().Where(a => a.Name != ScaffoldingAnnotationNames.ConnectionString));

        return modelBuilder;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual ModelBuilder VisitSequences(
        ModelBuilder modelBuilder,
        ICollection<DatabaseSequence> sequences)
    {
        foreach (var sequence in sequences)
        {
            VisitSequence(modelBuilder, sequence);
        }

        return modelBuilder;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual SequenceBuilder? VisitSequence(ModelBuilder modelBuilder, DatabaseSequence sequence)
    {
        if (string.IsNullOrEmpty(sequence.Name))
        {
            _reporter.WriteWarning(DesignStrings.SequencesRequireName);
            return null;
        }

        Type? sequenceType = null;
        if (sequence.StoreType != null)
        {
            sequenceType = _scaffoldingTypeMapper.FindMapping(
                    sequence.StoreType,
                    keyOrIndex: false,
                    rowVersion: false)
                ?.ClrType;
        }

        if (sequenceType != null
            && !Sequence.SupportedTypes.Contains(sequenceType))
        {
            _reporter.WriteWarning(DesignStrings.BadSequenceType(sequence.Name, sequence.StoreType));
            return null;
        }

        var builder = sequenceType != null
            ? modelBuilder.HasSequence(sequenceType, sequence.Name, sequence.Schema)
            : modelBuilder.HasSequence(sequence.Name, sequence.Schema);

        if (sequence.IncrementBy.HasValue)
        {
            builder.IncrementsBy(sequence.IncrementBy.Value);
        }

        if (sequence.MaxValue.HasValue)
        {
            builder.HasMax(sequence.MaxValue.Value);
        }

        if (sequence.MinValue.HasValue)
        {
            builder.HasMin(sequence.MinValue.Value);
        }

        if (sequence.StartValue.HasValue)
        {
            builder.StartsAt(sequence.StartValue.Value);
        }

        if (sequence.IsCyclic.HasValue)
        {
            builder.IsCyclic(sequence.IsCyclic.Value);
        }

        return builder;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual ModelBuilder VisitTables(ModelBuilder modelBuilder, ICollection<DatabaseTable> tables)
    {
        foreach (var table in tables)
        {
            VisitTable(modelBuilder, table);
        }

        return modelBuilder;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual EntityTypeBuilder? VisitTable(ModelBuilder modelBuilder, DatabaseTable table)
    {
        var entityTypeName = GetEntityTypeName(table);

        var builder = modelBuilder.Entity(entityTypeName);

        var dbSetName = GetDbSetName(table);
        builder.Metadata.SetDbSetName(dbSetName);

        if (table is DatabaseView)
        {
            builder.ToView(table.Name, table.Schema);
        }
        else
        {
            builder.ToTable(table.Name, table.Schema);
        }

        if (table.Comment != null)
        {
            builder.Metadata.SetComment(table.Comment);
        }

        VisitColumns(builder, table.Columns);

        if (table.PrimaryKey != null)
        {
            var keyBuilder = VisitPrimaryKey(builder, table);

            if (keyBuilder == null)
            {
                _reporter.WriteWarning(DesignStrings.UnableToGenerateEntityType(table.DisplayName()));

                modelBuilder.Model.RemoveEntityType(entityTypeName);
                return null;
            }
        }
        else
        {
            builder.HasNoKey();
        }

        VisitUniqueConstraints(builder, table.UniqueConstraints);
        VisitIndexes(builder, table.Indexes);

        foreach (var trigger in table.Triggers)
        {
            builder.ToTable(
                table.Name, table.Schema, tb => tb
                    .HasTrigger(trigger.Name)
                    .Metadata.AddAnnotations(trigger.GetAnnotations()));
        }

        builder.Metadata.AddAnnotations(table.GetAnnotations());

        return builder;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual EntityTypeBuilder VisitColumns(EntityTypeBuilder builder, ICollection<DatabaseColumn> columns)
    {
        foreach (var column in columns)
        {
            VisitColumn(builder, column);
        }

        return builder;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual PropertyBuilder? VisitColumn(EntityTypeBuilder builder, DatabaseColumn column)
    {
        var typeScaffoldingInfo = GetTypeScaffoldingInfo(column);

        if (typeScaffoldingInfo == null)
        {
            _unmappedColumns.Add(column);
            _reporter.WriteWarning(
                DesignStrings.CannotFindTypeMappingForColumn(column.DisplayName(), column.StoreType));
            return null;
        }

        var clrType = typeScaffoldingInfo.ClrType;
        if (column.IsNullable)
        {
            clrType = clrType.MakeNullable();
        }

        if (clrType == typeof(bool)
            && column.DefaultValueSql != null
            && column.DefaultValue == null)
        {
            _reporter.WriteWarning(
                DesignStrings.NonNullableBoooleanColumnHasDefaultConstraint(column.DisplayName()));

            clrType = clrType.MakeNullable();
        }

        var property = typeScaffoldingInfo.IsPrimitiveCollection
            ? new PropertyBuilder(builder.PrimitiveCollection(clrType, GetPropertyName(column)).Metadata)
            : builder.Property(clrType, GetPropertyName(column));

        property.HasColumnName(column.Name);

        if (!typeScaffoldingInfo.IsInferred
            && !string.IsNullOrWhiteSpace(column.StoreType))
        {
            property.HasColumnType(column.StoreType);
        }

        if (typeScaffoldingInfo.ScaffoldUnicode.HasValue)
        {
            property.IsUnicode(typeScaffoldingInfo.ScaffoldUnicode.Value);
        }

        if (typeScaffoldingInfo.ScaffoldFixedLength == true)
        {
            property.IsFixedLength();
        }

        if (typeScaffoldingInfo.ScaffoldMaxLength.HasValue)
        {
            property.HasMaxLength(typeScaffoldingInfo.ScaffoldMaxLength.Value);
        }

        if (typeScaffoldingInfo.ScaffoldPrecision.HasValue)
        {
            if (typeScaffoldingInfo.ScaffoldScale.HasValue)
            {
                property.HasPrecision(
                    typeScaffoldingInfo.ScaffoldPrecision.Value,
                    typeScaffoldingInfo.ScaffoldScale.Value);
            }
            else
            {
                property.HasPrecision(typeScaffoldingInfo.ScaffoldPrecision.Value);
            }
        }

        if (column.ValueGenerated == ValueGenerated.OnAdd)
        {
            property.ValueGeneratedOnAdd();
        }

        if (column.ValueGenerated == ValueGenerated.OnUpdate)
        {
            property.ValueGeneratedOnUpdate();
        }

        if (column.ValueGenerated == ValueGenerated.OnAddOrUpdate)
        {
            property.ValueGeneratedOnAddOrUpdate();
        }

        if (column.DefaultValue != null)
        {
            property.HasDefaultValue(column.DefaultValue);
        }

        if (column.DefaultValueSql != null)
        {
            property.HasDefaultValueSql(column.DefaultValueSql);
        }

        if (column.ComputedColumnSql != null)
        {
            if (column.ComputedColumnSql.Length == 0)
            {
                property.HasComputedColumnSql();
            }
            else
            {
                property.HasComputedColumnSql(column.ComputedColumnSql, column.IsStored);
            }
        }

        if (column.Comment != null)
        {
            property.HasComment(column.Comment);
        }

        if (column.Collation != null)
        {
            property.UseCollation(column.Collation);
        }

        if (!(column.Table.PrimaryKey?.Columns.Contains(column) ?? false))
        {
            property.IsRequired(!column.IsNullable);
        }

        if ((bool?)column[ScaffoldingAnnotationNames.ConcurrencyToken] == true)
        {
            property.IsConcurrencyToken();
        }

        property.Metadata.SetColumnOrder(column.Table.Columns.IndexOf(column));

        property.Metadata.AddAnnotations(
            column.GetAnnotations().Where(a => a.Name is not ScaffoldingAnnotationNames.ConcurrencyToken
                and not ScaffoldingAnnotationNames.ClrType));

        return property;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual KeyBuilder? VisitPrimaryKey(EntityTypeBuilder builder, DatabaseTable table)
    {
        var primaryKey = table.PrimaryKey!;

        var unmappedColumns = primaryKey.Columns
            .Where(_unmappedColumns.Contains)
            .Select(c => c.Name)
            .ToList();
        if (unmappedColumns.Count > 0)
        {
            _reporter.WriteWarning(
                DesignStrings.PrimaryKeyErrorPropertyNotFound(
                    table.DisplayName(),
                    string.Join(CultureInfo.CurrentCulture.TextInfo.ListSeparator, unmappedColumns)));
            return null;
        }

        var keyBuilder = builder.HasKey(primaryKey.Columns.Select(GetPropertyName).ToArray());

        if (primaryKey.Columns is [{ ValueGenerated: null, DefaultValueSql: null }])
        {
            var property = builder.Metadata.FindProperty(GetPropertyName(primaryKey.Columns[0]));
            if (property != null)
            {
                var conventionalValueGenerated = ValueGenerationConvention.GetValueGenerated(property);
                if (conventionalValueGenerated == ValueGenerated.OnAdd)
                {
                    property.ValueGenerated = ValueGenerated.Never;
                }
            }
        }

        if (!string.IsNullOrEmpty(primaryKey.Name)
            && primaryKey.Name != keyBuilder.Metadata.GetDefaultName())
        {
            keyBuilder.HasName(primaryKey.Name);
        }

        keyBuilder.Metadata.AddAnnotations(primaryKey.GetAnnotations());

        return keyBuilder;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual EntityTypeBuilder VisitUniqueConstraints(
        EntityTypeBuilder builder,
        ICollection<DatabaseUniqueConstraint> uniqueConstraints)
    {
        foreach (var uniqueConstraint in uniqueConstraints)
        {
            VisitUniqueConstraint(builder, uniqueConstraint);
        }

        return builder;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual IndexBuilder? VisitUniqueConstraint(
        EntityTypeBuilder builder,
        DatabaseUniqueConstraint uniqueConstraint)
    {
        var unmappedColumns = uniqueConstraint.Columns
            .Where(_unmappedColumns.Contains)
            .Select(c => c.Name)
            .ToList();
        if (unmappedColumns.Count > 0)
        {
            _reporter.WriteWarning(
                DesignStrings.UnableToScaffoldIndexMissingProperty(
                    uniqueConstraint.Name,
                    string.Join(CultureInfo.CurrentCulture.TextInfo.ListSeparator, unmappedColumns)));
            return null;
        }

        var propertyNames = uniqueConstraint.Columns.Select(GetPropertyName).ToArray();
        var indexBuilder = string.IsNullOrEmpty(uniqueConstraint.Name)
            ? builder.HasIndex(propertyNames)
            : builder.HasIndex(propertyNames, uniqueConstraint.Name);
        indexBuilder = indexBuilder.IsUnique();
        indexBuilder.Metadata.AddAnnotations(uniqueConstraint.GetAnnotations());

        return indexBuilder;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual EntityTypeBuilder VisitIndexes(EntityTypeBuilder builder, ICollection<DatabaseIndex> indexes)
    {
        foreach (var index in indexes)
        {
            VisitIndex(builder, index);
        }

        return builder;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual IndexBuilder? VisitIndex(EntityTypeBuilder builder, DatabaseIndex index)
    {
        var unmappedColumns = index.Columns
            .Where(_unmappedColumns.Contains)
            .Select(c => c.Name)
            .ToList();
        if (unmappedColumns.Count > 0)
        {
            _reporter.WriteWarning(
                DesignStrings.UnableToScaffoldIndexMissingProperty(
                    index.Name,
                    string.Join(CultureInfo.CurrentCulture.TextInfo.ListSeparator, unmappedColumns)));
            return null;
        }

        var propertyNames = index.Columns.Select(GetPropertyName).ToArray();
        var indexBuilder = string.IsNullOrEmpty(index.Name)
            ? builder.HasIndex(propertyNames)
            : builder.HasIndex(propertyNames, index.Name);

        indexBuilder = indexBuilder.IsUnique(index.IsUnique);

        if (index.IsDescending.Any(desc => desc))
        {
            indexBuilder = indexBuilder.IsDescending(index.IsDescending.ToArray());
        }

        if (index.Filter != null)
        {
            indexBuilder = indexBuilder.HasFilter(index.Filter);
        }

        indexBuilder.Metadata.AddAnnotations(index.GetAnnotations());

        return indexBuilder;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual ModelBuilder VisitForeignKeys(
        ModelBuilder modelBuilder,
        IList<DatabaseForeignKey> foreignKeys)
    {
        foreach (var fk in foreignKeys.OrderByDescending(fk => fk.IsConstrained))
        {
            VisitForeignKey(modelBuilder, fk);
        }

        // Note: must completely assign all foreign keys before assigning
        // navigation properties otherwise naming of navigation properties
        // when there are multiple foreign keys does not work.
        foreach (var entityType in modelBuilder.Model.GetEntityTypes())
        {
            if (((IEntityType)entityType).IsSimpleManyToManyJoinEntityType())
            {
                var fks = entityType.GetForeignKeys().ToArray();
                var leftEntityType = fks[0].PrincipalEntityType;
                var rightEntityType = fks[1].PrincipalEntityType;

                var leftExistingIdentifiers = ExistingIdentifiers(leftEntityType);
                var leftNavigationPropertyCandidateName =
                    _candidateNamingService.GetDependentEndCandidateNavigationPropertyName(fks[1]);
                if (!_options.NoPluralize)
                {
                    leftNavigationPropertyCandidateName = _pluralizer.Pluralize(leftNavigationPropertyCandidateName);
                }

                var leftNavigationPropertyName =
                    _cSharpUtilities.GenerateCSharpIdentifier(
                        leftNavigationPropertyCandidateName,
                        leftExistingIdentifiers,
                        singularizePluralizer: null,
                        uniquifier: NavigationUniquifier);

                // The skip navigation is only added to the model below, so make the name visible to the right-hand
                // side, which otherwise generates the same name when the join table references a single entity type.
                leftExistingIdentifiers.Add(leftNavigationPropertyName);

                var rightExistingIdentifiers = ExistingIdentifiers(rightEntityType);
                var rightNavigationPropertyCandidateName =
                    _candidateNamingService.GetDependentEndCandidateNavigationPropertyName(fks[0]);
                if (!_options.NoPluralize)
                {
                    rightNavigationPropertyCandidateName = _pluralizer.Pluralize(rightNavigationPropertyCandidateName);
                }

                var rightNavigationPropertyName =
                    _cSharpUtilities.GenerateCSharpIdentifier(
                        rightNavigationPropertyCandidateName,
                        rightExistingIdentifiers,
                        singularizePluralizer: null,
                        uniquifier: NavigationUniquifier);

                var leftSkipNavigation = leftEntityType.AddSkipNavigation(
                    leftNavigationPropertyName, memberInfo: null, targetEntityType: rightEntityType, collection: true, onDependent: false);
                leftSkipNavigation.SetForeignKey(fks[0]);
                var rightSkipNavigation = rightEntityType.AddSkipNavigation(
                    rightNavigationPropertyName, memberInfo: null, targetEntityType: leftEntityType, collection: true, onDependent: false);
                rightSkipNavigation.SetForeignKey(fks[1]);
                leftSkipNavigation.SetInverse(rightSkipNavigation);
                rightSkipNavigation.SetInverse(leftSkipNavigation);
                continue;
            }

            foreach (var foreignKey in entityType.GetForeignKeys())
            {
                AddNavigationProperties(foreignKey);
            }
        }

        return modelBuilder;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual IMutableForeignKey? VisitForeignKey(ModelBuilder modelBuilder, DatabaseForeignKey foreignKey)
    {
        if (foreignKey.PrincipalTable == null)
        {
            _reporter.WriteWarning(
                DesignStrings.ForeignKeyScaffoldErrorPrincipalTableNotFound(foreignKey.DisplayName()));
            return null;
        }

        if (foreignKey.Table == null)
        {
            return null;
        }

        var dependentEntityType = modelBuilder.Model.FindEntityType(GetEntityTypeName(foreignKey.Table));
        if (dependentEntityType == null)
        {
            return null;
        }

        var unmappedDependentColumns = foreignKey.Columns
            .Where(_unmappedColumns.Contains)
            .Select(c => c.Name)
            .ToList();
        if (unmappedDependentColumns.Count > 0)
        {
            _reporter.WriteWarning(
                DesignStrings.ForeignKeyScaffoldErrorPropertyNotFound(
                    foreignKey.DisplayName(),
                    string.Join(CultureInfo.CurrentCulture.TextInfo.ListSeparator, unmappedDependentColumns)));
            return null;
        }

        var dependentProperties = foreignKey.Columns
            .Select(GetPropertyName)
            .Select(name => dependentEntityType.FindProperty(name)!)
            .ToList()
            .AsReadOnly();

        var principalEntityType = modelBuilder.Model.FindEntityType(GetEntityTypeName(foreignKey.PrincipalTable));
        if (principalEntityType == null)
        {
            _reporter.WriteWarning(
                DesignStrings.ForeignKeyScaffoldErrorPrincipalTableScaffoldingError(
                    foreignKey.DisplayName(),
                    foreignKey.PrincipalTable.DisplayName()));
            return null;
        }

        var unmappedPrincipalColumns = foreignKey.PrincipalColumns
            .Where(pc => principalEntityType.FindProperty(GetPropertyName(pc)) == null)
            .Select(pc => pc.Name)
            .ToList();
        if (unmappedPrincipalColumns.Count > 0)
        {
            _reporter.WriteWarning(
                DesignStrings.ForeignKeyScaffoldErrorPropertyNotFound(
                    foreignKey.DisplayName(),
                    string.Join(CultureInfo.CurrentCulture.TextInfo.ListSeparator, unmappedPrincipalColumns)));
            return null;
        }

        var principalPropertiesMap = foreignKey.PrincipalColumns
            .Select(fc => (Property: principalEntityType.FindProperty(GetPropertyName(fc))!, Column: fc)).ToList();
        var principalProperties = principalPropertiesMap
            .Select(tuple => tuple.Property)
            .ToList();

        var principalKey = principalEntityType.FindKey(principalProperties);
        IMutableIndex? principalIndex = null;
        if (principalKey == null)
        {
            principalIndex = principalEntityType
                .GetIndexes()
                .FirstOrDefault(i => i.Properties.SequenceEqual(principalProperties) && i.IsUnique);
            if (principalIndex == null)
            {
                var principalColumns = foreignKey.PrincipalColumns.Select(c => c.Name).ToList();

                _reporter.WriteWarning(
                    DesignStrings.ForeignKeyScaffoldErrorPrincipalKeyNotFound(
                        foreignKey.DisplayName(),
                        string.Join(CultureInfo.CurrentCulture.TextInfo.ListSeparator, principalColumns),
                        principalEntityType.Name));

                return null;
            }
        }

        // Check this before changing the principal model below, so that a foreign key that is skipped leaves it unchanged.
        if (!ForeignKey.AreCompatible(
                principalProperties, dependentProperties, principalEntityType, dependentEntityType, shouldThrow: false))
        {
            _reporter.WriteWarning(
                DesignStrings.ForeignKeyScaffoldErrorTypeMismatch(
                    foreignKey.DisplayName(),
                    dependentProperties.Format(includeTypes: true),
                    principalProperties.Format(includeTypes: true)));

            return null;
        }

        if (principalKey == null)
        {
            // ensure all principal properties are non-nullable even if the columns
            // are nullable on the database. EF's concept of a key requires this.
            var nullablePrincipalProperties =
                principalPropertiesMap.Where(tuple => tuple.Property.IsNullable).ToList();
            if (nullablePrincipalProperties.Count > 0)
            {
                _reporter.WriteWarning(
                    DesignStrings.ForeignKeyPrincipalEndContainsNullableColumns(
                        foreignKey.DisplayName(),
                        principalIndex!.GetDatabaseName(),
                        nullablePrincipalProperties.Select(tuple => tuple.Column.DisplayName()).ToList()
                            .Aggregate((a, b) => a + "," + b)));

                nullablePrincipalProperties.ForEach(tuple => tuple.Property.IsNullable = false);
            }

            principalKey = principalEntityType.AddKey(principalProperties);
        }

        var existingForeignKey = dependentEntityType.FindForeignKey(dependentProperties, principalKey, principalEntityType);
        if (existingForeignKey is not null)
        {
            // The database checks both constraints, so the foreign key is only as deferrable as the stricter of them.
            // ConstraintDeferrability values are ordered from the strictest. A value that wasn't reported is ignored,
            // as is the value of a constraint that the database doesn't enforce.
            if (foreignKey.IsConstrained
                && foreignKey.Deferrability is { } deferrability
                && (_foreignKeysWithUnknownDeferrability.Remove(existingForeignKey)
                    || deferrability < existingForeignKey.GetDeferrability()))
            {
                existingForeignKey.SetDeferrability(deferrability == ConstraintDeferrability.NotDeferrable ? null : deferrability);
            }

            _reporter.WriteWarning(
                DesignStrings.ForeignKeyWithSameFacetsExists(
                    foreignKey.DisplayName(),
                    (string?)existingForeignKey[RelationalAnnotationNames.Name] ?? existingForeignKey.GetDefaultName()));

            return null;
        }

        var newForeignKey = dependentEntityType.AddForeignKey(
            dependentProperties, principalKey, principalEntityType);
        newForeignKey.IsConstrained = foreignKey.IsConstrained;

        var dependentKey = dependentEntityType.FindKey(dependentProperties);
        var dependentIndexes = dependentEntityType.GetIndexes()
            .Where(i => i.Properties.SequenceEqual(dependentProperties));
        newForeignKey.IsUnique = dependentKey != null
            || dependentIndexes.Any(
                i => i.IsUnique
                    && !HasRowRestrictingFilter(
                        i.GetFilter(),
                        foreignKey.Columns.Select(c => c.Name),
                        foreignKey.Table.Columns.Select(c => c.Name)));

        if (!string.IsNullOrEmpty(foreignKey.Name)
            && foreignKey.Name != newForeignKey.GetDefaultName())
        {
            newForeignKey.SetConstraintName(foreignKey.Name);
        }

        AssignOnDeleteAction(foreignKey, newForeignKey);
        AssignOnUpdateAction(foreignKey, newForeignKey);

        if (foreignKey.Deferrability is not { } newDeferrability)
        {
            _foreignKeysWithUnknownDeferrability.Add(newForeignKey);
        }
        else if (newDeferrability != ConstraintDeferrability.NotDeferrable)
        {
            newForeignKey.SetDeferrability(newDeferrability);
        }

        newForeignKey.AddAnnotations(foreignKey.GetAnnotations());

        return newForeignKey;
    }

    private const string NullGuardTerm =
        """(?:\[(?<bracket>(?:[^\]]|\]\])+)\]|"(?<quote>(?:[^"]|"")+)"|`(?<backtick>(?:[^`]|``)+)`|(?<bare>[\p{L}_][\p{L}\p{N}_$]*))\s+IS\s+NOT\s+NULL""";

    private static readonly Regex NullGuardTermRegex = new(
        NullGuardTerm,
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(1000.0));

    private static readonly Regex NullGuardFilterRegex = new(
        $@"^[\s(]*{NullGuardTerm}(?:[\s)]*\sAND\s[\s(]*{NullGuardTerm})*[\s)]*$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant,
        TimeSpan.FromMilliseconds(1000.0));

    // A unique index with a filter only guarantees uniqueness for the rows that satisfy the filter, so it does not make the
    // foreign key one-to-one. The exception is a filter that only excludes rows where the foreign key columns are null:
    // those rows don't take part in the relationship, and this is the filter that providers generate by convention
    // for unique indexes over nullable columns. Parsing arbitrary SQL is out of scope, so only this exact shape is
    // recognized; anything else is assumed to restrict the rows. Wrongly assuming a restriction results in a collection
    // navigation, which works for any data, while wrongly assuming uniqueness results in a reference navigation that
    // throws when multiple dependents exist.
    // The names in the filter are resolved against all the columns of the table, not just the foreign key columns, because
    // case-sensitive databases can have columns that differ only by case, and the filter could refer to a different one.
    private static bool HasRowRestrictingFilter(
        string? filter,
        IEnumerable<string> foreignKeyColumns,
        IEnumerable<string> tableColumns)
    {
        if (string.IsNullOrWhiteSpace(filter))
        {
            return false;
        }

        try
        {
            if (!NullGuardFilterRegex.IsMatch(filter))
            {
                return true;
            }

            var foreignKeyColumnSet = foreignKeyColumns.ToHashSet(StringComparer.Ordinal);
            var tableColumnList = tableColumns.ToList();
            foreach (Match match in NullGuardTermRegex.Matches(filter))
            {
                var name = match.Groups["bracket"].Success
                    ? match.Groups["bracket"].Value.Replace("]]", "]")
                    : match.Groups["quote"].Success
                        ? match.Groups["quote"].Value.Replace("\"\"", "\"")
                        : match.Groups["backtick"].Success
                            ? match.Groups["backtick"].Value.Replace("``", "`")
                            : match.Groups["bare"].Value;

                // A bare NULL is the keyword, which makes the predicate always false, not a column.
                if (match.Groups["bare"].Success
                    && name.Equals("NULL", StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }

                // Prefer the exact name. Only fall back to ignoring case if that identifies a single column, since databases
                // that are not case-sensitive resolve names this way and an ambiguous name can't be attributed to a column.
                var column = tableColumnList.Contains(name, StringComparer.Ordinal) ? name : tableColumnList.Where(c => string.Equals(c, name, StringComparison.OrdinalIgnoreCase)).ToList() is [var single] ? single : null;

                if (column == null
                    || !foreignKeyColumnSet.Contains(column))
                {
                    return true;
                }
            }

            return false;
        }
        catch (RegexMatchTimeoutException)
        {
            // Not something we can recognize, so assume that it restricts the rows.
            return true;
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void AddNavigationProperties(IMutableForeignKey foreignKey)
    {
        var dependentEndExistingIdentifiers = ExistingIdentifiers(foreignKey.DeclaringEntityType);
        var dependentEndNavigationPropertyCandidateName =
            _candidateNamingService.GetDependentEndCandidateNavigationPropertyName(foreignKey);
        var dependentEndNavigationPropertyName =
            _cSharpUtilities.GenerateCSharpIdentifier(
                dependentEndNavigationPropertyCandidateName,
                dependentEndExistingIdentifiers,
                singularizePluralizer: null,
                uniquifier: NavigationUniquifier);

        foreignKey.SetDependentToPrincipal(dependentEndNavigationPropertyName);

        if (foreignKey.DeclaringEntityType.IsKeyless)
        {
            return;
        }

        var principalEndExistingIdentifiers = ExistingIdentifiers(foreignKey.PrincipalEntityType);
        var principalEndNavigationPropertyCandidateName = foreignKey.IsSelfReferencing()
            ? string.Format(
                CultureInfo.CurrentCulture,
                SelfReferencingPrincipalEndNavigationNamePattern,
                dependentEndNavigationPropertyName)
            : _candidateNamingService.GetPrincipalEndCandidateNavigationPropertyName(
                foreignKey, dependentEndNavigationPropertyName);

        if (!foreignKey.IsUnique
            && !foreignKey.IsSelfReferencing())
        {
            principalEndNavigationPropertyCandidateName = _options.NoPluralize
                ? principalEndNavigationPropertyCandidateName
                : _pluralizer.Pluralize(principalEndNavigationPropertyCandidateName);
        }

        var principalEndNavigationPropertyName =
            _cSharpUtilities.GenerateCSharpIdentifier(
                principalEndNavigationPropertyCandidateName,
                principalEndExistingIdentifiers,
                singularizePluralizer: null,
                uniquifier: NavigationUniquifier);

        foreignKey.SetPrincipalToDependent(principalEndNavigationPropertyName);
    }

    // Stores the names of the EntityType itself and its Properties, but does not include any Navigation Properties
    private readonly Dictionary<IReadOnlyEntityType, List<string>> _entityTypeAndPropertyIdentifiers =
        [];

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual List<string> ExistingIdentifiers(IReadOnlyEntityType entityType)
    {
        if (!_entityTypeAndPropertyIdentifiers.TryGetValue(entityType, out var existingIdentifiers))
        {
            existingIdentifiers = [entityType.Name];
            existingIdentifiers.AddRange(entityType.GetProperties().Select(p => p.Name));
            _entityTypeAndPropertyIdentifiers[entityType] = existingIdentifiers;
        }

        existingIdentifiers.AddRange(entityType.GetNavigations().Select(p => p.Name));
        existingIdentifiers.AddRange(entityType.GetSkipNavigations().Select(p => p.Name));
        return existingIdentifiers;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual TypeScaffoldingInfo? GetTypeScaffoldingInfo(DatabaseColumn column)
        => column.StoreType == null
            ? null
            : _scaffoldingTypeMapper.FindMapping(
                column.StoreType,
                column.IsKeyOrIndex(),
                column.IsRowVersion(),
                _foreignKeyClrTypes.TryGetValue(column, out var foreignKeyClrType)
                    ? foreignKeyClrType
                    : (Type?)column[ScaffoldingAnnotationNames.ClrType]);

    // A foreign key column can have a different store type than the principal column it references, for example
    // bigint referencing int. EF can't map foreign keys with different CLR types, so where it is safe, the dependent
    // column is scaffolded with the CLR type of the principal column and keeps its own store type.
    // It is safe when the principal CLR type can represent every value that can be written to the column:
    //   - the column has a wider integral type than the principal, since non-null values must exist in the principal.
    //     At least one constrained foreign key without nullable composite columns must guarantee this.
    //   - the column is decimal and the principal is integral, with the same constraint requirement.
    //   - the column is integral and the principal is a decimal with a scale of 0 that fits in the column. This CLR
    //     widening doesn't require a constraint. Converting other decimal values to an integral type truncates or throws.
    // The columns of a foreign key are changed together or not at all, and columns that are referenced by another foreign
    // key, have a default value or are row versions are not changed. Other foreign keys are skipped with a warning.
    private void ResolveForeignKeyColumnTypes(DatabaseModel databaseModel)
    {
        _foreignKeyClrTypes.Clear();

        var typeInfos = new Dictionary<DatabaseColumn, TypeScaffoldingInfo?>();
        var foreignKeys = new List<DatabaseForeignKey>();
        var principalColumns = new HashSet<DatabaseColumn>();
        var principalColumnsByDependent = new Dictionary<DatabaseColumn, List<DatabaseColumn>>();
        var mismatchedColumns = new HashSet<DatabaseColumn>();
        var constrainedColumns = new HashSet<DatabaseColumn>();

        foreach (var foreignKey in databaseModel.Tables.SelectMany(table => table.ForeignKeys))
        {
            if (foreignKey.PrincipalTable == null
                || foreignKey.Columns.Count != foreignKey.PrincipalColumns.Count
                || !HasPrincipalKey(foreignKey)
                // A table is not scaffolded if a primary key column can't be mapped, so neither are the foreign keys to it.
                || foreignKey.PrincipalTable.PrimaryKey?.Columns.Any(c => GetClrType(c) == null) == true)
            {
                continue;
            }

            foreignKeys.Add(foreignKey);

            var constrained = foreignKey.IsConstrained
                && (foreignKey.Columns.Count == 1 || !foreignKey.Columns.Any(c => c.IsNullable));

            for (var i = 0; i < foreignKey.Columns.Count; i++)
            {
                var dependentColumn = foreignKey.Columns[i];
                var principalColumn = foreignKey.PrincipalColumns[i];
                principalColumns.Add(principalColumn);

                var dependentClrType = GetClrType(dependentColumn);
                var principalClrType = GetClrType(principalColumn);
                if (dependentClrType == null
                    || principalClrType == null)
                {
                    continue;
                }

                if (!principalColumnsByDependent.TryGetValue(dependentColumn, out var referencedColumns))
                {
                    principalColumnsByDependent[dependentColumn] = referencedColumns = [];
                }

                referencedColumns.Add(principalColumn);

                if (constrained)
                {
                    constrainedColumns.Add(dependentColumn);
                }

                if (dependentClrType != principalClrType)
                {
                    mismatchedColumns.Add(dependentColumn);
                }
            }
        }

        if (mismatchedColumns.Count == 0)
        {
            return;
        }

        var candidates = new Dictionary<DatabaseColumn, Type>();
        foreach (var column in mismatchedColumns)
        {
            var referencedColumns = principalColumnsByDependent[column];
            var principalClrType = GetClrType(referencedColumns[0]);
            if (principalColumns.Contains(column)
                || principalClrType == null
                || referencedColumns.Any(c => GetClrType(c) != principalClrType)
                || column.StoreType == null
                || column.IsRowVersion()
                || column.DefaultValue != null)
            {
                continue;
            }

            // Use the type that the store type maps to on its own, not any CLR type hint from the provider,
            // since the store type determines which values the column can hold.
            var storeClrType = _scaffoldingTypeMapper.FindMapping(column.StoreType, column.IsKeyOrIndex(), rowVersion: false)
                ?.ClrType.UnwrapNullableType();
            if (storeClrType == null
                || !CanUseForeignKeyClrType(storeClrType, principalClrType, referencedColumns.Select(c => GetTypeInfo(c)!))
                || (storeClrType != principalClrType
                    && principalClrType != typeof(decimal)
                    && !constrainedColumns.Contains(column)))
            {
                continue;
            }

            var mapping = _scaffoldingTypeMapper.FindMapping(
                column.StoreType, column.IsKeyOrIndex(), rowVersion: false, principalClrType);

            if (mapping?.ClrType.UnwrapNullableType() == principalClrType)
            {
                candidates[column] = principalClrType;
            }
        }

        // The columns of a foreign key must all be changed or none, otherwise the foreign key is skipped anyway.
        // Removing the columns of one such foreign key can make another foreign key that shares a column unresolvable.
        bool changed;
        do
        {
            changed = false;

            foreach (var foreignKey in foreignKeys)
            {
                var resolvable = true;
                for (var i = 0; i < foreignKey.Columns.Count; i++)
                {
                    var dependentClrType = GetClrType(foreignKey.Columns[i]);
                    var principalClrType = GetClrType(foreignKey.PrincipalColumns[i]);
                    if (dependentClrType == null
                        || principalClrType == null
                        || (dependentClrType != principalClrType
                            && !candidates.ContainsKey(foreignKey.Columns[i])))
                    {
                        resolvable = false;
                        break;
                    }
                }

                if (!resolvable)
                {
                    foreach (var column in foreignKey.Columns)
                    {
                        changed |= candidates.Remove(column);
                    }
                }
            }
        }
        while (changed);

        foreach (var (column, clrType) in candidates)
        {
            _foreignKeyClrTypes[column] = clrType;
        }

        TypeScaffoldingInfo? GetTypeInfo(DatabaseColumn column)
        {
            if (!typeInfos.TryGetValue(column, out var typeInfo))
            {
                typeInfo = GetTypeScaffoldingInfo(column);
                typeInfos[column] = typeInfo;
            }

            return typeInfo;
        }

        Type? GetClrType(DatabaseColumn column)
            => GetTypeInfo(column)?.ClrType.UnwrapNullableType();
    }

    // A column is only changed to a type that has a smaller or equal range, so that the values in the column are always
    // representable.
    private static readonly Dictionary<Type, Type[]> SafeIntegralForeignKeyClrTypes = new()
    {
        [typeof(sbyte)] = [typeof(short), typeof(int), typeof(long)],
        [typeof(byte)] = [typeof(short), typeof(ushort), typeof(int), typeof(uint), typeof(long), typeof(ulong)],
        [typeof(short)] = [typeof(int), typeof(long)],
        [typeof(ushort)] = [typeof(int), typeof(uint), typeof(long), typeof(ulong)],
        [typeof(int)] = [typeof(long)],
        [typeof(uint)] = [typeof(long), typeof(ulong)],
        [typeof(long)] = [],
        [typeof(ulong)] = []
    };

    // The number of decimal digits for which all values fit in a signed integral type. Unsigned types can't hold the
    // negative values of a decimal column, so they are not included.
    private static readonly Dictionary<Type, int> SignedIntegralDigits = new()
    {
        [typeof(sbyte)] = 2,
        [typeof(short)] = 4,
        [typeof(int)] = 9,
        [typeof(long)] = 18
    };

    private static bool CanUseForeignKeyClrType(
        Type dependentClrType,
        Type principalClrType,
        IEnumerable<TypeScaffoldingInfo> principalTypeInfos)
        => dependentClrType == principalClrType
            || (dependentClrType == typeof(decimal) && SafeIntegralForeignKeyClrTypes.ContainsKey(principalClrType))
            || (principalClrType == typeof(decimal) && principalTypeInfos.All(i => HoldsOnlyIntegersOfType(i, dependentClrType)))
            || (SafeIntegralForeignKeyClrTypes.TryGetValue(principalClrType, out var wider)
                && wider.Contains(dependentClrType));

    // Whether all the values of a decimal type are integers that fit in the integral type.
    private static bool HoldsOnlyIntegersOfType(TypeScaffoldingInfo decimalTypeInfo, Type integralClrType)
        => SignedIntegralDigits.TryGetValue(integralClrType, out var digits)
            && decimalTypeInfo.Scale == 0
            && decimalTypeInfo.Precision <= digits;

    // Whether the principal columns of the foreign key are a key or unique index of the principal table. If they are not,
    // the foreign key is not scaffolded, so the dependent columns don't need to match the principal columns.
    private static bool HasPrincipalKey(DatabaseForeignKey foreignKey)
    {
        var principalTable = foreignKey.PrincipalTable!;

        return principalTable.PrimaryKey?.Columns.SequenceEqual(foreignKey.PrincipalColumns) == true
            || principalTable.UniqueConstraints.Any(constraint => constraint.Columns.SequenceEqual(foreignKey.PrincipalColumns))
            || principalTable.Indexes.Any(index => index.IsUnique && index.Columns.SequenceEqual(foreignKey.PrincipalColumns));
    }

    private static void AssignOnDeleteAction(
        DatabaseForeignKey databaseForeignKey,
        IMutableForeignKey foreignKey)
        => foreignKey.DeleteBehavior = databaseForeignKey.OnDelete switch
        {
            ReferentialAction.Cascade => DeleteBehavior.Cascade,
            ReferentialAction.SetNull => DeleteBehavior.SetNull,
            ReferentialAction.SetDefault => DeleteBehavior.SetDefault,
            ReferentialAction.Restrict => DeleteBehavior.Restrict,
            _ => DeleteBehavior.ClientSetNull,
        };

    private static void AssignOnUpdateAction(
        DatabaseForeignKey databaseForeignKey,
        IMutableForeignKey foreignKey)
    {
        if (databaseForeignKey.OnUpdate is { } onUpdate and not ReferentialAction.NoAction)
        {
            foreignKey.SetOnUpdateAction(onUpdate);
        }
    }

    // TODO use CSharpUniqueNamer
    private static string NavigationUniquifier(string proposedIdentifier, ICollection<string>? existingIdentifiers)
    {
        if (existingIdentifiers?.Contains(proposedIdentifier) != true)
        {
            return proposedIdentifier;
        }

        var finalIdentifier =
            string.Format(CultureInfo.CurrentCulture, NavigationNameUniquifyingPattern, proposedIdentifier);
        var suffix = 1;
        while (existingIdentifiers.Contains(finalIdentifier))
        {
            finalIdentifier = proposedIdentifier + suffix;
            suffix++;
        }

        return finalIdentifier;
    }
}
