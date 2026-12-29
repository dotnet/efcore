// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Metadata.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class RelationalForeignKeyOverrides :
    ConventionAnnotatable,
    IMutableRelationalForeignKeyOverrides,
    IConventionRelationalForeignKeyOverrides,
    IRelationalForeignKeyOverrides
{
    private string? _constraintName;
    private ReferentialAction? _onDeleteAction;
    private ReferentialAction? _onUpdateAction;
    private InternalRelationalForeignKeyOverridesBuilder? _builder;

    private ConfigurationSource _configurationSource;
    private ConfigurationSource? _constraintNameConfigurationSource;
    private ConfigurationSource? _onDeleteActionConfigurationSource;
    private ConfigurationSource? _onUpdateActionConfigurationSource;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public RelationalForeignKeyOverrides(
        IReadOnlyForeignKey foreignKey,
        in StoreObjectIdentifier storeObject,
        ConfigurationSource configurationSource)
    {
        ForeignKey = foreignKey;
        StoreObject = storeObject;
        _configurationSource = configurationSource;
        _builder = new InternalRelationalForeignKeyOverridesBuilder(
            this, ((IConventionModel)foreignKey.DeclaringEntityType.Model).Builder);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual IReadOnlyForeignKey ForeignKey { get; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual StoreObjectIdentifier StoreObject { get; }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override bool IsReadOnly
        => ((Annotatable)ForeignKey).IsReadOnly;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual InternalRelationalForeignKeyOverridesBuilder Builder
    {
        [DebuggerStepThrough]
        get => _builder
            ?? throw new InvalidOperationException(
                CoreStrings.ObjectRemovedFromModel(
                    $"{ForeignKey.Properties.Format()} - {StoreObject.DisplayName()}"));
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual bool IsInModel
        => _builder is not null
            && ((IConventionAnnotatable)ForeignKey).IsInModel;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void SetRemovedFromModel()
        => _builder = null;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static void Attach(IConventionForeignKey foreignKey, IConventionRelationalForeignKeyOverrides detachedOverrides)
    {
        var builder = GetOrCreate(
            (IMutableForeignKey)foreignKey,
            detachedOverrides.StoreObject,
            detachedOverrides.GetConfigurationSource()).Builder;

        if (detachedOverrides.GetConstraintNameConfigurationSource() is { } constraintNameConfigurationSource)
        {
            builder.HasConstraintName(detachedOverrides.ConstraintName, constraintNameConfigurationSource);
        }

        if (detachedOverrides.GetOnDeleteActionConfigurationSource() is { } onDeleteActionConfigurationSource)
        {
            builder.OnDelete(detachedOverrides.OnDeleteAction, onDeleteActionConfigurationSource);
        }

        if (detachedOverrides.GetOnUpdateActionConfigurationSource() is { } onUpdateActionConfigurationSource)
        {
            builder.OnUpdate(detachedOverrides.OnUpdateAction, onUpdateActionConfigurationSource);
        }

        builder.MergeAnnotationsFrom((RelationalForeignKeyOverrides)detachedOverrides);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual ConfigurationSource GetConfigurationSource()
        => _configurationSource;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual void UpdateConfigurationSource(ConfigurationSource configurationSource)
        => _configurationSource = configurationSource.Max(_configurationSource);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual string? ConstraintName
    {
        get => _constraintName;
        set => SetConstraintName(value, ConfigurationSource.Explicit);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual string? SetConstraintName(string? name, ConfigurationSource configurationSource)
    {
        EnsureMutable();

        _constraintName = name;
        _constraintNameConfigurationSource = name == null
            ? null
            : configurationSource.Max(_constraintNameConfigurationSource);

        return name;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual ConfigurationSource? GetConstraintNameConfigurationSource()
        => _constraintNameConfigurationSource;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual ReferentialAction? OnDeleteAction
    {
        get => _onDeleteAction;
        set => SetOnDeleteAction(value, ConfigurationSource.Explicit);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual ReferentialAction? SetOnDeleteAction(ReferentialAction? onDeleteAction, ConfigurationSource configurationSource)
    {
        EnsureMutable();

        _onDeleteAction = onDeleteAction;
        _onDeleteActionConfigurationSource = onDeleteAction == null
            ? null
            : configurationSource.Max(_onDeleteActionConfigurationSource);

        return onDeleteAction;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual ConfigurationSource? GetOnDeleteActionConfigurationSource()
        => _onDeleteActionConfigurationSource;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual ReferentialAction? OnUpdateAction
    {
        get => _onUpdateAction;
        set => SetOnUpdateAction(value, ConfigurationSource.Explicit);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual ReferentialAction? SetOnUpdateAction(ReferentialAction? onUpdateAction, ConfigurationSource configurationSource)
    {
        EnsureMutable();

        _onUpdateAction = onUpdateAction;
        _onUpdateActionConfigurationSource = onUpdateAction == null
            ? null
            : configurationSource.Max(_onUpdateActionConfigurationSource);

        return onUpdateAction;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public virtual ConfigurationSource? GetOnUpdateActionConfigurationSource()
        => _onUpdateActionConfigurationSource;

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static IReadOnlyRelationalForeignKeyOverrides? Find(IReadOnlyForeignKey foreignKey, in StoreObjectIdentifier storeObject)
        => ((IReadOnlyStoreObjectDictionary<IReadOnlyRelationalForeignKeyOverrides>?)
                foreignKey[RelationalAnnotationNames.RelationalOverrides])
            ?.Find(storeObject);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static IEnumerable<IReadOnlyRelationalForeignKeyOverrides>? Get(IReadOnlyAnnotatable annotatable)
        => ((IReadOnlyStoreObjectDictionary<IReadOnlyRelationalForeignKeyOverrides>?)
                annotatable[RelationalAnnotationNames.RelationalOverrides])
            ?.GetValues();

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static RelationalForeignKeyOverrides GetOrCreate(
        IMutableForeignKey foreignKey,
        in StoreObjectIdentifier storeObject,
        ConfigurationSource configurationSource)
        => GetOrCreate(foreignKey, foreignKey, storeObject, configurationSource);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    /// <remarks>
    ///     The overrides are stored on <paramref name="annotatable" />. That's the entity type instead of the foreign key when the
    ///     foreign key linking the tables of the entity type hasn't been added to the model yet.
    /// </remarks>
    public static RelationalForeignKeyOverrides GetOrCreate(
        IMutableAnnotatable annotatable,
        IReadOnlyForeignKey foreignKey,
        in StoreObjectIdentifier storeObject,
        ConfigurationSource configurationSource)
    {
        var tableOverrides =
            (StoreObjectDictionary<RelationalForeignKeyOverrides>?)annotatable[RelationalAnnotationNames.RelationalOverrides];
        if (tableOverrides == null)
        {
            tableOverrides = new StoreObjectDictionary<RelationalForeignKeyOverrides>();
            annotatable[RelationalAnnotationNames.RelationalOverrides] = tableOverrides;
        }

        var overrides = tableOverrides.Find(storeObject);
        if (overrides == null)
        {
            overrides = new RelationalForeignKeyOverrides(foreignKey, storeObject, configurationSource);
            tableOverrides.Add(storeObject, overrides);
        }
        else
        {
            overrides.UpdateConfigurationSource(configurationSource);
        }

        return overrides;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public static RelationalForeignKeyOverrides? Remove(
        IMutableForeignKey foreignKey,
        in StoreObjectIdentifier storeObject)
    {
        var tableOverrides =
            (StoreObjectDictionary<RelationalForeignKeyOverrides>?)foreignKey[RelationalAnnotationNames.RelationalOverrides];
        var overrides = tableOverrides?.Remove(storeObject);
        overrides?.SetRemovedFromModel();

        return overrides;
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    public override string ToString()
        => ((IRelationalForeignKeyOverrides)this).ToDebugString(MetadataDebugStringOptions.SingleLineDefault);

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [EntityFrameworkInternal]
    public virtual DebugView DebugView
        => new(
            () => ((IRelationalForeignKeyOverrides)this).ToDebugString(),
            () => ((IRelationalForeignKeyOverrides)this).ToDebugString(MetadataDebugStringOptions.LongDefault));

    /// <inheritdoc />
    IForeignKey IRelationalForeignKeyOverrides.ForeignKey
    {
        [DebuggerStepThrough]
        get => (IForeignKey)ForeignKey;
    }

    /// <inheritdoc />
    IMutableForeignKey IMutableRelationalForeignKeyOverrides.ForeignKey
    {
        [DebuggerStepThrough]
        get => (IMutableForeignKey)ForeignKey;
    }

    /// <inheritdoc />
    IConventionForeignKey IConventionRelationalForeignKeyOverrides.ForeignKey
    {
        [DebuggerStepThrough]
        get => (IConventionForeignKey)ForeignKey;
    }

    /// <inheritdoc />
    IConventionRelationalForeignKeyOverridesBuilder IConventionRelationalForeignKeyOverrides.Builder
    {
        [DebuggerStepThrough]
        get => Builder;
    }

    /// <inheritdoc />
    [DebuggerStepThrough]
    string? IConventionRelationalForeignKeyOverrides.SetConstraintName(string? name, bool fromDataAnnotation)
        => SetConstraintName(name, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <inheritdoc />
    [DebuggerStepThrough]
    ReferentialAction? IConventionRelationalForeignKeyOverrides.SetOnDeleteAction(
        ReferentialAction? onDeleteAction,
        bool fromDataAnnotation)
        => SetOnDeleteAction(onDeleteAction, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);

    /// <inheritdoc />
    [DebuggerStepThrough]
    ReferentialAction? IConventionRelationalForeignKeyOverrides.SetOnUpdateAction(
        ReferentialAction? onUpdateAction,
        bool fromDataAnnotation)
        => SetOnUpdateAction(onUpdateAction, fromDataAnnotation ? ConfigurationSource.DataAnnotation : ConfigurationSource.Convention);
}
