// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Diagnostics.CodeAnalysis;
using System.Text;
using Microsoft.EntityFrameworkCore.Metadata.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Extensions.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Metadata.Internal;
using Microsoft.EntityFrameworkCore.SqlServer.Storage.Internal;

namespace Microsoft.EntityFrameworkCore.SqlServer.Infrastructure.Internal;

/// <summary>
///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
///     the same compatibility standards as public APIs. It may be changed or removed without notice in
///     any release. You should only use it directly in your code with extreme caution and knowing that
///     doing so can result in application failures when updating to a new Entity Framework Core release.
/// </summary>
public class SqlServerModelValidator(
    ModelValidatorDependencies dependencies,
    RelationalModelValidatorDependencies relationalDependencies)
    : RelationalModelValidator(dependencies, relationalDependencies)
{
    private int _entityFullTextIndexCount;

    /// <inheritdoc />
    public override void Validate(IModel model, IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        base.Validate(model, logger);

        ValidateFullTextCatalogs(model, logger);
    }

    /// <inheritdoc />
    protected override void ValidateEntityType(
        IEntityType entityType,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        _entityFullTextIndexCount = 0;

        base.ValidateEntityType(entityType, logger);

        ValidateTemporalTable(entityType, logger);
    }

    /// <inheritdoc />
    protected override void ValidateProperty(
        IProperty property,
        ITypeBase structuralType,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        ValidateVectorProperty(property, logger);

        base.ValidateProperty(property, structuralType, logger);

        ValidateDecimalColumn(property, logger);
    }

    /// <inheritdoc />
    protected override void ValidateForeignKey(
        IForeignKey foreignKey,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        base.ValidateForeignKey(foreignKey, logger);

        ValidateForeignKeyDeferrability(foreignKey);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void ValidateForeignKeyDeferrability(IForeignKey foreignKey)
    {
        if (foreignKey.GetDeferrability() != ConstraintDeferrability.NotDeferrable)
        {
            throw new InvalidOperationException(
                SqlServerStrings.DeferrableForeignKeysNotSupported(
                    foreignKey.Properties.Format(), foreignKey.DeclaringEntityType.DisplayName()));
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void ValidateDecimalColumn(
        IProperty property,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        if (property.DeclaringType.IsMappedToJson())
        {
            return;
        }

        if (property is not IConventionProperty conventionProperty
            || conventionProperty.ClrType.UnwrapNullableType() != typeof(decimal)
            || conventionProperty.IsForeignKey())
        {
            return;
        }

        var valueConverterConfigurationSource = conventionProperty.GetValueConverterConfigurationSource();
        var valueConverterProviderType = conventionProperty.GetValueConverter()?.ProviderClrType;
        if (!ConfigurationSource.Convention.Overrides(valueConverterConfigurationSource)
            && typeof(decimal) != valueConverterProviderType)
        {
            return;
        }

        var columnTypeConfigurationSource = conventionProperty.GetColumnTypeConfigurationSource();
        if (((columnTypeConfigurationSource == null
                    && ConfigurationSource.Convention.Overrides(conventionProperty.GetTypeMappingConfigurationSource()))
                || (columnTypeConfigurationSource != null
                    && ConfigurationSource.Convention.Overrides(columnTypeConfigurationSource)))
            && (ConfigurationSource.Convention.Overrides(conventionProperty.GetPrecisionConfigurationSource())
                || ConfigurationSource.Convention.Overrides(conventionProperty.GetScaleConfigurationSource())))
        {
            logger.DecimalTypeDefaultWarning(property);
        }

        if (conventionProperty.IsKey())
        {
            logger.DecimalTypeKeyWarning(property);
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void ValidateVectorProperty(
        IProperty property,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        if (property.FindTypeMapping() is SqlServerVectorTypeMapping vectorTypeMapping)
        {
            if (property.DeclaringType.IsMappedToJson())
            {
                throw new InvalidOperationException(
                    SqlServerStrings.VectorPropertiesNotSupportedInJson(property.DeclaringType.DisplayName(), property.Name));
            }

            if (vectorTypeMapping.Size is null)
            {
                throw new InvalidOperationException(
                    SqlServerStrings.VectorDimensionsMissing(property.DeclaringType.DisplayName(), property.Name));
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void ValidateByteIdentityMapping(
        IProperty property,
        in StoreObjectIdentifier table,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        if (property.DeclaringType.IsMappedToJson())
        {
            return;
        }

        if (property.ClrType.UnwrapNullableType() == typeof(byte)
            && property.GetValueGenerationStrategy(table) == SqlServerValueGenerationStrategy.IdentityColumn)
        {
            logger.ByteIdentityColumnWarning(property);
        }
    }

    /// <inheritdoc />
    protected override void ValidateTable(
        IReadOnlyList<IEntityType> mappedTypes,
        in StoreObjectIdentifier table,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        base.ValidateTable(mappedTypes, table, logger);

        foreach (var entityType in mappedTypes)
        {
            foreach (var property in entityType.GetDeclaredProperties())
            {
                ValidateByteIdentityMapping(property, table, logger);
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override void ValidateValueGeneration(
        IKey key,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        var entityType = key.DeclaringEntityType;
        if (entityType.GetMappingStrategy() == RelationalAnnotationNames.TpcMappingStrategy
            && entityType.BaseType == null)
        {
            foreach (var storeGeneratedProperty in key.Properties.Where(p => (p.ValueGenerated & ValueGenerated.OnAdd) != 0
                         && p.GetValueGenerationStrategy() == SqlServerValueGenerationStrategy.IdentityColumn))
            {
                logger.TpcStoreGeneratedIdentityWarning(storeGeneratedProperty);
            }
        }
    }

    /// <inheritdoc />
    protected override void ValidateTypeMapping(
        IProperty property,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        base.ValidateTypeMapping(property, logger);

        var strategy = property.GetValueGenerationStrategy();
        var propertyType = property.ClrType;

        if (strategy == SqlServerValueGenerationStrategy.IdentityColumn
            && !SqlServerPropertyExtensions.IsCompatibleWithValueGeneration(property))
        {
            throw new InvalidOperationException(
                SqlServerStrings.IdentityBadType(
                    property.Name, property.DeclaringType.DisplayName(), propertyType.ShortDisplayName()));
        }

        if (strategy is SqlServerValueGenerationStrategy.SequenceHiLo or SqlServerValueGenerationStrategy.Sequence
            && !SqlServerPropertyExtensions.IsCompatibleWithValueGeneration(property))
        {
            throw new InvalidOperationException(
                SqlServerStrings.SequenceBadType(
                    property.Name, property.DeclaringType.DisplayName(), propertyType.ShortDisplayName()));
        }
    }

    /// <inheritdoc />
    protected override void ValidateIndex(
        IIndex index,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        base.ValidateIndex(index, logger);

        ValidateIndexIncludeProperties(index);
        ValidateFullTextIndex(index);
        ValidateVectorIndex(index);

#pragma warning disable EF1001 // Internal EF Core API usage.
        if (index.IsJsonIndex())
#pragma warning restore EF1001 // Internal EF Core API usage.
        {
            ValidateUnsupportedJsonIndexOptions(index);
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void ValidateIndexIncludeProperties(IIndex index)
    {
        var includeProperties = index.GetIncludeProperties();
        if (includeProperties?.Count > 0)
        {
#pragma warning disable EF1001 // Internal EF Core API usage.
            var notFound = includeProperties
                .FirstOrDefault(i =>
                {
                    var propertyBase = RelationalModel.FindPropertyBaseByPath(index.DeclaringEntityType, i);
                    return propertyBase == null
                        || (propertyBase is IComplexProperty complexProperty
                            && !complexProperty.ComplexType.IsMappedToJson());
                });
#pragma warning restore EF1001 // Internal EF Core API usage.

            if (notFound != null)
            {
                throw new InvalidOperationException(
                    SqlServerStrings.IncludePropertyNotFound(
                        notFound,
                        index.DisplayName(),
                        index.DeclaringEntityType.DisplayName()));
            }

            foreach (var includeProperty in includeProperties)
            {
#pragma warning disable EF1001 // Internal EF Core API usage.
                var propertyBase = RelationalModel.FindPropertyBaseByPath(index.DeclaringEntityType, includeProperty)!;
#pragma warning restore EF1001 // Internal EF Core API usage.
                if (propertyBase.DeclaringType.IsMappedToJson())
                {
                    throw new InvalidOperationException(
                        SqlServerStrings.IncludePropertyInJsonMappedType(
                            includeProperty,
                            index.DisplayName(),
                            index.DeclaringEntityType.DisplayName()));
                }
            }

            var duplicateProperty = includeProperties
                .GroupBy(i => i)
                .Where(g => g.Count() > 1)
                .Select(y => y.Key)
                .FirstOrDefault();

            if (duplicateProperty != null)
            {
                throw new InvalidOperationException(
                    SqlServerStrings.IncludePropertyDuplicated(
                        index.DeclaringEntityType.DisplayName(),
                        duplicateProperty,
                        index.DisplayName()));
            }

            var coveredProperty = includeProperties
                .FirstOrDefault(i => index.Properties.Any(p => i == p.Name));

            if (coveredProperty != null)
            {
                throw new InvalidOperationException(
                    SqlServerStrings.IncludePropertyInIndex(
                        index.DeclaringEntityType.DisplayName(),
                        coveredProperty,
                        index.DisplayName()));
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void ValidateFullTextIndex(
        IIndex index)
    {
        if (!index.IsFullTextIndex())
        {
            return;
        }

        var entityType = index.DeclaringEntityType;

        ValidateUnsupportedIndexOptions(
            index,
            option => SqlServerStrings.FullTextIndexUnsupportedOption(index.DisplayName(), entityType.DisplayName(), option));

        if (++_entityFullTextIndexCount > 1)
        {
            throw new InvalidOperationException(
                SqlServerStrings.FullTextIndexDuplicateOnTable(
                    entityType.DisplayName()));
        }

        // Validate that a KEY INDEX name has been configured
        if (index.GetFullTextKeyIndex() is null)
        {
            throw new InvalidOperationException(
                SqlServerStrings.FullTextIndexMissingKeyIndex(
                    index.DisplayName(),
                    entityType.DisplayName()));
        }

        // Validate that FTS columns are text or varbinary types
        foreach (var propertyBase in index.Properties)
        {
            var property = propertyBase as IProperty;
            var typeMapping = (RelationalTypeMapping?)property?.FindTypeMapping();
            var storeType = typeMapping?.StoreTypeNameBase;
            if (!string.Equals(storeType, "varchar", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(storeType, "nvarchar", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(storeType, "varbinary", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(storeType, "binary", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException(
                    SqlServerStrings.FullTextIndexOnInvalidColumn(
                        index.DisplayName(),
                        entityType.DisplayName(),
                        propertyBase.Name));
            }
        }

        // Validate that language properties are part of the index
        if (index.GetFullTextLanguages() is { } languages)
        {
            foreach (var propertyName in languages.Keys)
            {
                if (!index.Properties.Any(p => p.Name == propertyName))
                {
                    throw new InvalidOperationException(
                        SqlServerStrings.FullTextIndexLanguagePropertyNotInIndex(
                            index.DisplayName(),
                            entityType.DisplayName(),
                            propertyName));
                }
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    [Experimental(EFDiagnostics.SqlServerVectorSearch)]
    protected virtual void ValidateVectorIndex(IIndex index)
    {
        if (index.IsVectorIndex())
        {
            ValidateUnsupportedIndexOptions(
                index,
                option => SqlServerStrings.VectorIndexUnsupportedOption(
                    index.DisplayName(), index.DeclaringEntityType.DisplayName(), option));

            if (index.Properties is not [var propertyBase])
            {
                throw new InvalidOperationException(
                    SqlServerStrings.VectorIndexRequiresSingleProperty(
                        index.DisplayName(),
                        index.DeclaringEntityType.DisplayName()));
            }

            if (index.GetVectorMetric() is null or "")
            {
                throw new InvalidOperationException(
                    SqlServerStrings.VectorIndexRequiresMetric(
                        index.DisplayName(),
                        index.DeclaringEntityType.DisplayName()));
            }

            if (index.GetVectorIndexType() is "")
            {
                throw new InvalidOperationException(
                    SqlServerStrings.VectorIndexRequiresType(
                        index.DisplayName(),
                        index.DeclaringEntityType.DisplayName()));
            }

            if (propertyBase is IProperty property && property.FindTypeMapping() is not SqlServerVectorTypeMapping)
            {
                throw new InvalidOperationException(
                    SqlServerStrings.VectorIndexOnNonVectorProperty(
                        index.DisplayName(),
                        index.DeclaringEntityType.DisplayName(),
                        propertyBase.Name));
            }
        }
    }

    private static void ValidateUnsupportedJsonIndexOptions(IIndex index)
    {
        var option = index switch
        {
            { IsUnique: true } => nameof(index.IsUnique),
            { IsDescending: not null } => nameof(index.IsDescending),
            _ when index.GetFilter() is not null => "Filter",
            _ when index.IsClustered() is true => "IsClustered",
            _ when index.GetIncludeProperties()?.Count > 0 => "IncludeProperties",
            _ when index.IsCreatedOnline() is true => "IsCreatedOnline",
            _ when index.GetSortInTempDb() is true => "SortInTempDb",
            _ when index.GetDataCompression() is not null => "DataCompression",
            _ => null
        };

        if (option is not null)
        {
            throw new InvalidOperationException(
                SqlServerStrings.JsonIndexUnsupportedOption(
                    index.DisplayName(), index.DeclaringEntityType.DisplayName(), option));
        }
    }

    private static void ValidateUnsupportedIndexOptions(IIndex index, Func<string, string> errorFactory)
    {
        var option = index switch
        {
            { IsUnique: true } => nameof(index.IsUnique),
            { IsDescending: not null } => nameof(index.IsDescending),
            _ when index.GetFilter() is not null => "Filter",
            _ when index.IsClustered() is not null => "IsClustered",
            _ when index.GetIncludeProperties() is not null => "IncludeProperties",
            _ when index.GetFillFactor() is not null => "FillFactor",
            _ when index.IsCreatedOnline() is not null => "IsCreatedOnline",
            _ when index.GetSortInTempDb() is not null => "SortInTempDb",
            _ when index.GetDataCompression() is not null => "DataCompression",
            _ => null
        };

        if (option is not null)
        {
            throw new InvalidOperationException(errorFactory(option));
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void ValidateTemporalTable(
        IEntityType entityType,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        if (!entityType.IsTemporal())
        {
            return;
        }

        if (entityType.BaseType != null)
        {
            throw new InvalidOperationException(SqlServerStrings.TemporalOnlyOnRoot(entityType.DisplayName()));
        }

        ValidateTemporalPeriodProperty(entityType, periodStart: true);
        ValidateTemporalPeriodProperty(entityType, periodStart: false);

        var derivedTableMappings = entityType.GetDerivedTypes().Select(t => t.GetTableName()).Distinct().ToList();
        if (derivedTableMappings.Count > 0
            && (derivedTableMappings.Count != 1 || derivedTableMappings.First() != entityType.GetTableName()))
        {
            throw new InvalidOperationException(SqlServerStrings.TemporalOnlySupportedForTPH(entityType.DisplayName()));
        }
    }

    private static void ValidateTemporalPeriodProperty(IEntityType temporalEntityType, bool periodStart)
    {
        var annotationPropertyName = periodStart
            ? temporalEntityType.GetPeriodStartPropertyName()
            : temporalEntityType.GetPeriodEndPropertyName();

        if (annotationPropertyName == null)
        {
            throw new InvalidOperationException(
                SqlServerStrings.TemporalMustDefinePeriodProperties(
                    temporalEntityType.DisplayName()));
        }

        var periodProperty = temporalEntityType.FindProperty(annotationPropertyName);
        if (periodProperty == null)
        {
            throw new InvalidOperationException(
                SqlServerStrings.TemporalExpectedPeriodPropertyNotFound(
                    temporalEntityType.DisplayName(), annotationPropertyName));
        }

        if (periodProperty.IsNullable
            || periodProperty.ClrType != typeof(DateTime))
        {
            throw new InvalidOperationException(
                SqlServerStrings.TemporalPeriodPropertyMustBeNonNullableDateTime(
                    temporalEntityType.DisplayName(), periodProperty.Name, nameof(DateTime)));
        }

        const string expectedPeriodColumnNameWithoutPrecision = "datetime2";
        const string expectedPeriodColumnNameWithPrecision = "datetime2({0})";

        var precision = periodProperty.GetPrecision();
        var expectedPeriodColumnName = precision != null
            ? string.Format(expectedPeriodColumnNameWithPrecision, precision.Value)
            : expectedPeriodColumnNameWithoutPrecision;

        if (periodProperty.GetColumnType() != expectedPeriodColumnName)
        {
            throw new InvalidOperationException(
                SqlServerStrings.TemporalPeriodPropertyMustBeMappedToDatetime2(
                    temporalEntityType.DisplayName(), periodProperty.Name, expectedPeriodColumnName));
        }

        if (periodProperty.TryGetDefaultValue(out _))
        {
            throw new InvalidOperationException(
                SqlServerStrings.TemporalPeriodPropertyCantHaveDefaultValue(
                    temporalEntityType.DisplayName(), periodProperty.Name));
        }

        if (periodProperty.ValueGenerated != ValueGenerated.OnAddOrUpdate)
        {
            throw new InvalidOperationException(
                SqlServerStrings.TemporalPropertyMappedToPeriodColumnMustBeValueGeneratedOnAddOrUpdate(
                    temporalEntityType.DisplayName(), periodProperty.Name, nameof(ValueGenerated.OnAddOrUpdate)));
        }

        // TODO: check that period property is excluded from query (once the annotation is added)
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override void ValidateSharedTableCompatibility(
        IReadOnlyList<IEntityType> mappedTypes,
        in StoreObjectIdentifier table,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        base.ValidateSharedTableCompatibility(mappedTypes, table, logger);

        ValidateMemoryOptimized(mappedTypes, table, logger);
        ValidateSqlOutputClause(mappedTypes, table, logger);
        ValidateTemporalTableSplitting(mappedTypes, table, logger);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void ValidateMemoryOptimized(
        IReadOnlyList<IEntityType> mappedTypes,
        in StoreObjectIdentifier table,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        var firstMappedType = mappedTypes[0];
        var isMemoryOptimized = firstMappedType.IsMemoryOptimized();
        foreach (var otherMappedType in mappedTypes.Skip(1))
        {
            if (isMemoryOptimized != otherMappedType.IsMemoryOptimized())
            {
                throw new InvalidOperationException(
                    SqlServerStrings.IncompatibleTableMemoryOptimizedMismatch(
                        table.DisplayName(), firstMappedType.DisplayName(), otherMappedType.DisplayName(),
                        isMemoryOptimized ? firstMappedType.DisplayName() : otherMappedType.DisplayName(),
                        !isMemoryOptimized ? firstMappedType.DisplayName() : otherMappedType.DisplayName()));
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void ValidateSqlOutputClause(
        IReadOnlyList<IEntityType> mappedTypes,
        in StoreObjectIdentifier table,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        bool? firstSqlOutputSetting = null;
        IEntityType? firstMappedType = null;
        foreach (var mappedType in mappedTypes)
        {
            if (((IConventionEntityType)mappedType).GetUseSqlOutputClauseConfigurationSource() is null)
            {
                continue;
            }

            if (firstSqlOutputSetting is null)
            {
                (firstSqlOutputSetting, firstMappedType) = (mappedType.IsSqlOutputClauseUsed(), mappedType);
            }
            else if (mappedType.IsSqlOutputClauseUsed() != firstSqlOutputSetting)
            {
                throw new InvalidOperationException(
                    SqlServerStrings.IncompatibleSqlOutputClauseMismatch(
                        table.DisplayName(), firstMappedType!.DisplayName(), mappedType.DisplayName(),
                        firstSqlOutputSetting.Value ? firstMappedType.DisplayName() : mappedType.DisplayName(),
                        !firstSqlOutputSetting.Value ? firstMappedType.DisplayName() : mappedType.DisplayName()));
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void ValidateTemporalTableSplitting(
        IReadOnlyList<IEntityType> mappedTypes,
        in StoreObjectIdentifier table,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        if (!mappedTypes.Any(t => t.IsTemporal())
            || mappedTypes.Select(t => t.GetRootType()).Distinct().Count() <= 1)
        {
            return;
        }

        // table splitting is only supported when all entities mapped to this table have consistent temporal period mappings also
        var expectedPeriodStartColumnName = default(string);
        var expectedPeriodEndColumnName = default(string);

        foreach (var mappedType in mappedTypes.Where(t => t.BaseType == null))
        {
            if (!mappedType.IsTemporal())
            {
                throw new InvalidOperationException(
                    SqlServerStrings.TemporalAllEntitiesMappedToSameTableMustBeTemporal(
                        mappedType.DisplayName()));
            }

            var periodStartPropertyName = mappedType.GetPeriodStartPropertyName();
            var periodEndPropertyName = mappedType.GetPeriodEndPropertyName();

            var periodStartProperty = mappedType.GetProperty(periodStartPropertyName!);
            var periodEndProperty = mappedType.GetProperty(periodEndPropertyName!);

            var periodStartColumnName = periodStartProperty.GetColumnName(table);
            var periodEndColumnName = periodEndProperty.GetColumnName(table);

            if (expectedPeriodStartColumnName == null)
            {
                expectedPeriodStartColumnName = periodStartColumnName;
            }
            else if (expectedPeriodStartColumnName != periodStartColumnName)
            {
                throw new InvalidOperationException(
                    SqlServerStrings.TemporalNotSupportedForTableSplittingWithInconsistentPeriodMapping(
                        "start",
                        mappedType.DisplayName(),
                        periodStartPropertyName,
                        periodStartColumnName,
                        expectedPeriodStartColumnName));
            }

            if (expectedPeriodEndColumnName == null)
            {
                expectedPeriodEndColumnName = periodEndColumnName;
            }
            else if (expectedPeriodEndColumnName != periodEndColumnName)
            {
                throw new InvalidOperationException(
                    SqlServerStrings.TemporalNotSupportedForTableSplittingWithInconsistentPeriodMapping(
                        "end",
                        mappedType.DisplayName(),
                        periodEndPropertyName,
                        periodEndColumnName,
                        expectedPeriodEndColumnName));
            }
        }
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected override void ValidateSharedColumnsCompatibility(
        IReadOnlyList<IEntityType> mappedTypes,
        in StoreObjectIdentifier storeObject,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        base.ValidateSharedColumnsCompatibility(mappedTypes, storeObject, logger);

        var identityColumns = new Dictionary<string, IProperty>();

        foreach (var property in mappedTypes.SelectMany(et => et.GetDeclaredProperties()))
        {
            var columnName = property.GetColumnName(storeObject);
            if (columnName == null)
            {
                continue;
            }

            if (property.GetValueGenerationStrategy(storeObject) == SqlServerValueGenerationStrategy.IdentityColumn)
            {
                identityColumns[columnName] = property;
            }
        }

        if (identityColumns.Count > 1)
        {
            var sb = new StringBuilder()
                .AppendJoin(identityColumns.Values.Select(p => "'" + p.DeclaringType.DisplayName() + "." + p.Name + "'"));
            throw new InvalidOperationException(SqlServerStrings.MultipleIdentityColumns(sb, storeObject.DisplayName()));
        }
    }

    /// <inheritdoc />
    protected override void ValidateCompatible(
        IProperty property,
        IProperty duplicateProperty,
        string columnName,
        in StoreObjectIdentifier storeObject,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        base.ValidateCompatible(property, duplicateProperty, columnName, storeObject, logger);

        var propertyStrategy = property.GetValueGenerationStrategy(storeObject);
        var duplicatePropertyStrategy = duplicateProperty.GetValueGenerationStrategy(storeObject);
        if (propertyStrategy != duplicatePropertyStrategy)
        {
            var isConflicting = ((IConventionProperty)property)
                .FindAnnotation(SqlServerAnnotationNames.ValueGenerationStrategy)
                ?.GetConfigurationSource()
                == ConfigurationSource.Explicit
                || propertyStrategy != SqlServerValueGenerationStrategy.None;
            var isDuplicateConflicting = ((IConventionProperty)duplicateProperty)
                .FindAnnotation(SqlServerAnnotationNames.ValueGenerationStrategy)
                ?.GetConfigurationSource()
                == ConfigurationSource.Explicit
                || duplicatePropertyStrategy != SqlServerValueGenerationStrategy.None;

            if (isConflicting && isDuplicateConflicting)
            {
                throw new InvalidOperationException(
                    SqlServerStrings.DuplicateColumnNameValueGenerationStrategyMismatch(
                        duplicateProperty.DeclaringType.DisplayName(),
                        duplicateProperty.Name,
                        property.DeclaringType.DisplayName(),
                        property.Name,
                        columnName,
                        storeObject.DisplayName()));
            }
        }
        else
        {
            switch (propertyStrategy)
            {
                case SqlServerValueGenerationStrategy.IdentityColumn:
                    var increment = property.GetIdentityIncrement(storeObject);
                    var duplicateIncrement = duplicateProperty.GetIdentityIncrement(storeObject);
                    if (increment != duplicateIncrement)
                    {
                        throw new InvalidOperationException(
                            SqlServerStrings.DuplicateColumnIdentityIncrementMismatch(
                                duplicateProperty.DeclaringType.DisplayName(),
                                duplicateProperty.Name,
                                property.DeclaringType.DisplayName(),
                                property.Name,
                                columnName,
                                storeObject.DisplayName()));
                    }

                    var seed = property.GetIdentitySeed(storeObject);
                    var duplicateSeed = duplicateProperty.GetIdentitySeed(storeObject);
                    if (seed != duplicateSeed)
                    {
                        throw new InvalidOperationException(
                            SqlServerStrings.DuplicateColumnIdentitySeedMismatch(
                                duplicateProperty.DeclaringType.DisplayName(),
                                duplicateProperty.Name,
                                property.DeclaringType.DisplayName(),
                                property.Name,
                                columnName,
                                storeObject.DisplayName()));
                    }

                    break;
                case SqlServerValueGenerationStrategy.SequenceHiLo:
                    if (property.GetHiLoSequenceName(storeObject) != duplicateProperty.GetHiLoSequenceName(storeObject)
                        || property.GetHiLoSequenceSchema(storeObject) != duplicateProperty.GetHiLoSequenceSchema(storeObject))
                    {
                        throw new InvalidOperationException(
                            SqlServerStrings.DuplicateColumnSequenceMismatch(
                                duplicateProperty.DeclaringType.DisplayName(),
                                duplicateProperty.Name,
                                property.DeclaringType.DisplayName(),
                                property.Name,
                                columnName,
                                storeObject.DisplayName()));
                    }

                    break;
            }
        }

        if (property.IsSparse(storeObject) != duplicateProperty.IsSparse(storeObject))
        {
            throw new InvalidOperationException(
                SqlServerStrings.DuplicateColumnSparsenessMismatch(
                    duplicateProperty.DeclaringType.DisplayName(),
                    duplicateProperty.Name,
                    property.DeclaringType.DisplayName(),
                    property.Name,
                    columnName,
                    storeObject.DisplayName()));
        }
    }

    /// <inheritdoc />
    protected override void ValidateCompatible(
        IKey key,
        IKey duplicateKey,
        string keyName,
        in StoreObjectIdentifier table,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        base.ValidateCompatible(key, duplicateKey, keyName, table, logger);

        key.AreCompatibleForSqlServer(duplicateKey, table, shouldThrow: true);
    }

    /// <inheritdoc />
    protected override void ValidateCompatible(
        IIndex index,
        IIndex duplicateIndex,
        string indexName,
        in StoreObjectIdentifier table,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        base.ValidateCompatible(index, duplicateIndex, indexName, table, logger);

        index.AreCompatibleForSqlServer(duplicateIndex, table, shouldThrow: true);
    }

    /// <summary>
    ///     This is an internal API that supports the Entity Framework Core infrastructure and not subject to
    ///     the same compatibility standards as public APIs. It may be changed or removed without notice in
    ///     any release. You should only use it directly in your code with extreme caution and knowing that
    ///     doing so can result in application failures when updating to a new Entity Framework Core release.
    /// </summary>
    protected virtual void ValidateFullTextCatalogs(
        IModel model,
        IDiagnosticsLogger<DbLoggerCategory.Model.Validation> logger)
    {
        // Validate that at most one catalog is marked as default
        var defaultCatalogCount = 0;

        foreach (var catalog in model.GetFullTextCatalogs())
        {
            if (catalog.IsDefault)
            {
                defaultCatalogCount++;

                if (defaultCatalogCount > 1)
                {
                    throw new InvalidOperationException(SqlServerStrings.FullTextMultipleDefaultCatalogs);
                }
            }
        }
    }

    /// <inheritdoc />
    protected override void ThrowPropertyNotMappedException(
        string propertyType,
        ITypeBase structuralType,
        IProperty unmappedProperty)
    {
        if (unmappedProperty.ClrType.FullName is "Microsoft.EntityFrameworkCore.HierarchyId"
                or "Microsoft.SqlServer.Types.SqlHierarchyId"
            || structuralType.ClrType.FullName is "Microsoft.EntityFrameworkCore.HierarchyId"
                or "Microsoft.SqlServer.Types.SqlHierarchyId")
        {
            throw new InvalidOperationException(
                SqlServerStrings.PropertyNotMappedHierarchyId(
                    propertyType,
                    structuralType.DisplayName(),
                    unmappedProperty.Name));
        }

        base.ThrowPropertyNotMappedException(propertyType, structuralType, unmappedProperty);
    }
}
