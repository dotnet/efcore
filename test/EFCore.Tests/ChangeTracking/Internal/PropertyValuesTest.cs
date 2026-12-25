// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Collections;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore.ChangeTracking.Internal;

public class PropertyValuesTest
{
    [Theory, InlineData(false), InlineData(true)]
    public void ToObject_does_not_read_a_present_optional_complex_property_after_materialization(bool hasNestedComplexProperty)
    {
        var stateManager = CreateStateManager(mb => mb.Entity<ComplexGetterOwner>(b =>
        {
            b.Ignore(e => e.DetailGetterCalls);
            b.ComplexProperty(
                e => e.Detail, cb =>
                {
                    cb.UsePropertyAccessMode(PropertyAccessMode.FieldDuringConstruction);
                    if (hasNestedComplexProperty)
                    {
                        // The nested optional complex property makes ToObject() read the detail to complete it
                        cb.ComplexProperty(d => d.Nested);
                    }
                    else
                    {
                        cb.Ignore(d => d.Nested);
                    }
                });
        }));
        var entity = new ComplexGetterOwner
        {
            Id = 1,
            Detail = new ComplexGetterDetail { Value = 7, Nested = hasNestedComplexProperty ? new ComplexGetterNested { Value = 8 } : null }
        };
        var entry = new EntityEntry<ComplexGetterOwner>(stateManager.GetOrCreateEntry(entity));

        var copy = Assert.IsType<ComplexGetterOwner>(entry.CurrentValues.ToObject());

        Assert.Equal(0, copy.DetailGetterCalls);
        Assert.Equal(7, copy.Detail!.Value);
        Assert.Equal(hasNestedComplexProperty ? 8 : null, copy.Detail.Nested?.Value);
    }

    [Fact]
    public void ToObject_sets_a_nested_complex_collection_without_setting_the_complex_property_declaring_it_again()
    {
        var stateManager = CreateStateManager(mb => mb.Entity<ComplexSetterOwner>(b =>
        {
            b.Ignore(e => e.DetailSetterCalls);
            b.ComplexProperty(
                e => e.Detail, cb =>
                {
                    cb.UsePropertyAccessMode(PropertyAccessMode.Property);
                    cb.ComplexCollection(d => d.Items);
                });
        }));
        var entity = new ComplexSetterOwner
        {
            Id = 1,
            Detail = new ComplexSetterDetail { Value = 7, Items = [new ComplexSetterItem { Value = 8 }] }
        };
        var entry = new EntityEntry<ComplexSetterOwner>(stateManager.GetOrCreateEntry(entity));

        var copy = Assert.IsType<ComplexSetterOwner>(entry.CurrentValues.ToObject());

        // Set once, when the detail is materialized
        Assert.Equal(1, copy.DetailSetterCalls);
        Assert.Equal(7, copy.Detail.Value);
        Assert.Equal(8, Assert.Single(copy.Detail.Items).Value);
    }

    [Fact]
    public async Task GetDatabaseValuesAsync_returns_a_faulted_task_for_a_disposed_context()
    {
        var stateManager = CreateStateManager(mb => mb.Entity<SimpleEntity>());
        var context = stateManager.Context;
        var entry = context.Entry(new SimpleEntity { Id = 1 });
        await context.DisposeAsync();

        var task = entry.GetDatabaseValuesAsync();

        await Assert.ThrowsAsync<ObjectDisposedException>(() => task);
    }

    [Fact]
    public void Can_safely_get_originalvalue_and_currentvalue_with_TryGetValue()
    {
        var stateManager = CreateStateManager(mb => mb.Entity<SimpleEntity>());

        const string NameValue = "Simple Name";
        const string NewNameValue = "A New Name";

        var entity = new SimpleEntity { Name = NameValue };

        var entityEntry = stateManager.GetOrCreateEntry(entity);
        entityEntry.SetEntityState(EntityState.Unchanged);
        var entry = new EntityEntry<SimpleEntity>(entityEntry);

        entity.Name = NewNameValue;

        var current = entry.CurrentValues.TryGetValue<string>("Name", out var currentName);
        var original = entry.OriginalValues.TryGetValue<string>("Name", out var originalName);

        Assert.True(current);
        Assert.True(original);

        Assert.Equal(NameValue, originalName);
        Assert.Equal(NewNameValue, currentName);
    }

    [Fact]
    public void TryGetValue_should_not_throw_error_when_property_does_not_exist()
    {
        var stateManager = CreateStateManager(mb => mb.Entity<SimpleEntity>());

        const string NameValue = "Simple Name";
        const string NewNameValue = "A New Name";

        var entity = new SimpleEntity { Name = NameValue };

        var entityEntry = stateManager.GetOrCreateEntry(entity);
        entityEntry.SetEntityState(EntityState.Unchanged);
        var entry = new EntityEntry<SimpleEntity>(entityEntry);

        entity.Name = NewNameValue;

        var current = entry.CurrentValues.TryGetValue<string>("Non_Existent_Property", out var non_existent_current);
        var original = entry.OriginalValues.TryGetValue<string>("Non_Existent_Property", out var non_existent_original);

        Assert.False(current);
        Assert.False(original);

        Assert.Null(non_existent_current);
        Assert.Null(non_existent_original);
    }

    public enum SetValues
    {
        Object,
        Dictionary,
        PropertyValues
    }

    [Theory, ClassData(typeof(DataGenerator<bool?, SetValues?>))]
    public void ToObject_with_null_complex_property(bool? useOriginalValues, SetValues? useSetValues)
    {
        var job = new Job { Id = 1, Name = "Job with No Error" };

        var result = GetToObjectResult(job, useOriginalValues, useSetValues);

        Assert.Equal("Job with No Error", result.Name);
        Assert.Null(result.Error);
    }

    [Theory, ClassData(typeof(DataGenerator<bool?, SetValues?>))]
    public void ToObject_with_all_nested_complex_properties_populated(bool? useOriginalValues, SetValues? useSetValues)
    {
        var job = new Job
        {
            Id = 1,
            Name = "Job with Error + Inner Errors",
            Error = new RootJobError
            {
                Code = "500",
                Message = "Internal Server Error",
                InnerError = new JobError
                {
                    Code = "501",
                    Message = "Not Implemented",
                    InnerError = new LeafJobError { Code = "502", Message = "Bad Gateway" }
                }
            }
        };

        var result = GetToObjectResult(job, useOriginalValues, useSetValues);

        Assert.Equal("Job with Error + Inner Errors", result.Name);
        Assert.NotNull(result.Error);
        Assert.Equal("500", result.Error!.Code);
        Assert.NotNull(result.Error.InnerError);
        Assert.Equal("501", result.Error.InnerError!.Code);
        Assert.NotNull(result.Error.InnerError.InnerError);
        Assert.Equal("502", result.Error.InnerError.InnerError!.Code);
    }

    [Theory, ClassData(typeof(DataGenerator<bool?, SetValues?>))]
    public void ToObject_with_null_nested_complex_property(bool? useOriginalValues, SetValues? useSetValues)
    {
        var job = new Job
        {
            Id = 1,
            Name = "Job with Error only",
            Error = new RootJobError { Code = "400", Message = "Bad Request" }
        };

        var result = GetToObjectResult(job, useOriginalValues, useSetValues);

        Assert.Equal("Job with Error only", result.Name);
        Assert.NotNull(result.Error);
        Assert.Equal("400", result.Error!.Code);
        Assert.Null(result.Error.InnerError);
    }

    [Theory, ClassData(typeof(DataGenerator<bool?, SetValues?>))]
    public void ToObject_with_complex_collection_containing_nested_nullable_complex_properties(
        bool? useOriginalValues,
        SetValues? useSetValues)
    {
        var job = new Job
        {
            Id = 1,
            Name = "Test Job",
            Errors =
            [
                new RootJobError
                {
                    Code = "400",
                    Message = "Bad Request",
                    InnerError = null
                },
                new RootJobError
                {
                    Code = "500",
                    Message = "Server Error",
                    InnerError = new JobError
                    {
                        Code = "501",
                        Message = "Not Implemented",
                        InnerError = null
                    }
                },
                new RootJobError
                {
                    Code = "503",
                    Message = "Service Unavailable",
                    InnerError = new JobError
                    {
                        Code = "504",
                        Message = "Gateway Timeout",
                        InnerError = new LeafJobError { Code = "505", Message = "Internal Error" }
                    }
                }
            ]
        };

        var result = GetToObjectResult(job, useOriginalValues, useSetValues);

        Assert.Equal("Test Job", result.Name);
        Assert.Null(result.Error);
        Assert.NotNull(result.Errors);
        Assert.Equal(3, result.Errors.Count);

        Assert.Equal("400", result.Errors[0].Code);
        Assert.Equal("Bad Request", result.Errors[0].Message);
        Assert.Null(result.Errors[0].InnerError);

        Assert.Equal("500", result.Errors[1].Code);
        Assert.Equal("Server Error", result.Errors[1].Message);
        Assert.NotNull(result.Errors[1].InnerError);
        Assert.Equal("501", result.Errors[1].InnerError!.Code);
        Assert.Null(result.Errors[1].InnerError!.InnerError);

        Assert.Equal("503", result.Errors[2].Code);
        Assert.NotNull(result.Errors[2].InnerError);
        Assert.Equal("504", result.Errors[2].InnerError!.Code);
        Assert.NotNull(result.Errors[2].InnerError!.InnerError);
        Assert.Equal("505", result.Errors[2].InnerError!.InnerError!.Code);
    }

    [Fact]
    public void OriginalValues_ToObject_with_complex_collection_for_added_entity()
    {
        var job = new Job
        {
            Id = 1,
            Name = "Added Job",
            Errors =
            [
                new RootJobError
                {
                    Code = "500",
                    Message = "Server Error",
                    InnerErrors =
                    [
                        new JobError { Code = "501", Message = "Not Implemented" }
                    ]
                }
            ]
        };

        var stateManager = CreateStateManager(BuildJobModel);
        var internalEntry = stateManager.GetOrCreateEntry(job);
        internalEntry.SetEntityState(EntityState.Added);
        var entry = new EntityEntry<Job>(internalEntry);

        var result = (Job)entry.OriginalValues.ToObject();

        Assert.NotSame(job, result);
        Assert.Equal("Added Job", result.Name);
        Assert.Single(result.Errors);

        var error = result.Errors[0];
        Assert.NotSame(job.Errors[0], error);
        Assert.Equal("500", error.Code);
        Assert.Equal("Server Error", error.Message);
        Assert.Single(error.InnerErrors);
        Assert.NotSame(job.Errors[0].InnerErrors[0], error.InnerErrors[0]);
        Assert.Equal("501", error.InnerErrors[0].Code);

        error.Code = "Changed";
        error.InnerErrors[0].Code = "Changed";

        Assert.Equal("500", job.Errors[0].Code);
        Assert.Equal("501", job.Errors[0].InnerErrors[0].Code);
    }

    [Theory, ClassData(typeof(DataGenerator<bool?, SetValues?>))]
    public void ToObject_with_null_complex_property_in_complex_collection_in_complex_collection(
        bool? useOriginalValues,
        SetValues? useSetValues)
    {
        var job = new Job
        {
            Id = 1,
            Name = "Double Collection Test",
            Errors =
            [
                new RootJobError
                {
                    Code = "400",
                    Message = "Bad Request",
                    InnerErrors =
                    [
                        new JobError
                        {
                            Code = "401",
                            Message = "Unauthorized",
                            InnerError = null
                        },
                        new JobError
                        {
                            Code = "402",
                            Message = "Payment Required",
                            InnerError = new LeafJobError { Code = "403", Message = "Forbidden" }
                        }
                    ]
                }
            ]
        };

        var result = GetToObjectResult(job, useOriginalValues, useSetValues);

        Assert.Equal("Double Collection Test", result.Name);
        Assert.Null(result.Error);
        Assert.NotNull(result.Errors);
        Assert.Single(result.Errors);

        var error = result.Errors[0];
        Assert.Equal("400", error.Code);
        Assert.Null(error.InnerError);
        Assert.NotNull(error.InnerErrors);
        Assert.Equal(2, error.InnerErrors.Count);

        Assert.Equal("401", error.InnerErrors[0].Code);
        Assert.Null(error.InnerErrors[0].InnerError);

        Assert.Equal("402", error.InnerErrors[1].Code);
        Assert.NotNull(error.InnerErrors[1].InnerError);
        Assert.Equal("403", error.InnerErrors[1].InnerError!.Code);
    }

    [Theory, ClassData(typeof(DataGenerator<bool?, SetValues?>))]
    public void ToObject_with_null_complex_property_in_complex_collection_element_in_complex_property(
        bool? useOriginalValues,
        SetValues? useSetValues)
    {
        var job = new Job
        {
            Id = 1,
            Name = "Nested Collection Test",
            Error = new RootJobError
            {
                Code = "500",
                Message = "Server Error",
                InnerErrors =
                [
                    new JobError
                    {
                        Code = "501",
                        Message = "Not Implemented",
                        InnerError = null
                    },
                    new JobError
                    {
                        Code = "502",
                        Message = "Bad Gateway",
                        InnerError = new LeafJobError { Code = "503", Message = "Service Unavailable" }
                    }
                ]
            }
        };

        var result = GetToObjectResult(
            job, useOriginalValues, useSetValues, mb =>
            {
                mb.Entity<Job>(b =>
                {
                    b.ComplexProperty(
                        e => e.Error, eb =>
                        {
                            eb.ComplexProperty(ne => ne.InnerError, neb => neb.ComplexProperty(dne => dne.InnerError));
                            eb.ComplexCollection(ne => ne.InnerErrors, neb => neb.ComplexProperty(dne => dne.InnerError));
                        });
                    b.ComplexCollection(
                        e => e.Errors, eb =>
                        {
                            eb.ComplexProperty(ne => ne.InnerError, neb => neb.ComplexProperty(dne => dne.InnerError));
                            eb.ComplexCollection(ne => ne.InnerErrors, neb => neb.ComplexProperty(dne => dne.InnerError));
                        });
                });
            });

        Assert.Equal("Nested Collection Test", result.Name);
        Assert.NotNull(result.Error);
        Assert.Equal("500", result.Error!.Code);
        Assert.Null(result.Error.InnerError);
        Assert.NotNull(result.Error.InnerErrors);
        Assert.Equal(2, result.Error.InnerErrors.Count);

        Assert.Equal("501", result.Error.InnerErrors[0].Code);
        Assert.Null(result.Error.InnerErrors[0].InnerError);

        Assert.Equal("502", result.Error.InnerErrors[1].Code);
        Assert.NotNull(result.Error.InnerErrors[1].InnerError);
        Assert.Equal("503", result.Error.InnerErrors[1].InnerError!.Code);
    }

    [Fact]
    public void Detailed_errors_for_complex_collection_not_initialized()
    {
        var job = new Job
        {
            Id = 1,
            Name = "Null Collection Test",
            Errors =
            [
                new RootJobError { Code = "400", Message = "Bad Request" }
            ]
        };

        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        BuildJobModel(modelBuilder);
        var model = modelBuilder.FinalizeModel();
        model.SetRuntimeAnnotation(CoreAnnotationNames.DetailedErrorsEnabled, true);
        var stateManager = CreateStateManager(model);

        var internalEntry = stateManager.GetOrCreateEntry(job);
        internalEntry.SetEntityState(EntityState.Unchanged);

        // Null the collection after tracking to trigger the guard on access
        job.Errors = null!;

        var codeProperty = internalEntry.EntityType
            .FindComplexProperty("Errors")!.ComplexType.FindProperty("Code")!;

        Assert.Equal(
            CoreStrings.ComplexCollectionNotInitialized("Job", "Errors"),
            Assert.Throws<InvalidOperationException>(() => codeProperty.GetGetter().GetClrValueUsingContainingEntity(job, new[] { 0 }))
                .Message);
    }

    [Fact]
    public void Detailed_errors_for_complex_collection_ordinal_out_of_range()
    {
        var job = new Job
        {
            Id = 1,
            Name = "Out Of Range Test",
            Errors =
            [
                new RootJobError { Code = "400", Message = "Bad Request" }
            ]
        };

        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        BuildJobModel(modelBuilder);
        var model = modelBuilder.FinalizeModel();
        model.SetRuntimeAnnotation(CoreAnnotationNames.DetailedErrorsEnabled, true);
        var stateManager = CreateStateManager(model);

        var internalEntry = stateManager.GetOrCreateEntry(job);
        internalEntry.SetEntityState(EntityState.Unchanged);

        // Remove an element to make the tracked ordinal out of range
        job.Errors.Clear();

        var codeProperty = internalEntry.EntityType
            .FindComplexProperty("Errors")!.ComplexType.FindProperty("Code")!;

        Assert.Equal(
            CoreStrings.ComplexCollectionOrdinalOutOfRange(0, "Job", "Errors", 0),
            Assert.Throws<InvalidOperationException>(() => codeProperty.GetGetter().GetClrValueUsingContainingEntity(job, new[] { 0 }))
                .Message);
    }

    #region Helpers

    private static IStateManager CreateStateManager(Action<ModelBuilder> buildModel)
    {
        var modelBuilder = InMemoryTestHelpers.Instance.CreateConventionBuilder();
        buildModel(modelBuilder);
        var model = modelBuilder.FinalizeModel();
        return CreateStateManager(model);
    }

    [Theory, InlineData(false, false), InlineData(true, false), InlineData(false, true), InlineData(true, true)]
    public void SetValues_with_required_complex_property_nested_in_complex_collection(bool useOriginalValues, bool useDictionary)
    {
        var stateManager = CreateStateManager(
            mb => mb.Entity<Order>().ComplexCollection(e => e.Lines, lb => lb.ComplexProperty(l => l.Discount)));

        var order = new Order { Id = 1, Lines = [] };
        var internalEntry = stateManager.GetOrCreateEntry(order);
        internalEntry.SetEntityState(EntityState.Unchanged);
        var entry = new EntityEntry<Order>(internalEntry);
        var values = useOriginalValues ? entry.OriginalValues : entry.CurrentValues;

        var dto = new OrderDto
        {
            Id = 1,
            Lines =
            [
                new OrderLineDto
                {
                    Product = "Tea",
                    Quantity = 2,
                    Discount = new DiscountDto { Code = "SPRING", Percent = 10 }
                }
            ]
        };

        if (useDictionary)
        {
            values.SetValues(ToDictionary(dto, internalEntry.EntityType));
        }
        else
        {
            values.SetValues(dto);
        }

        var line = Assert.Single(((Order)values.ToObject()).Lines);
        Assert.Equal("Tea", line.Product);
        Assert.Equal(2, line.Quantity);
        Assert.NotNull(line.Discount);
        Assert.Equal("SPRING", line.Discount.Code);
        Assert.Equal(10, line.Discount.Percent);
    }

    private static IStateManager CreateStateManager(IModel model)
    {
        var serviceProvider = InMemoryTestHelpers.Instance.CreateContextServices(model);
        return serviceProvider.GetRequiredService<IStateManager>();
    }

    private static void BuildJobModel(ModelBuilder mb)
        => mb.Entity<Job>(b =>
        {
            b.ComplexProperty(
                e => e.Error, eb =>
                {
                    eb.ComplexProperty(ne => ne.InnerError, neb => neb.ComplexProperty(dne => dne.InnerError));
                });
            b.ComplexCollection(
                e => e.Errors, eb =>
                {
                    eb.ComplexProperty(ne => ne.InnerError, neb => neb.ComplexProperty(dne => dne.InnerError));
                    eb.ComplexCollection(ne => ne.InnerErrors, neb => neb.ComplexProperty(dne => dne.InnerError));
                });
        });

    private static Job GetToObjectResult(
        Job job,
        bool? useOriginalValues,
        SetValues? useSetValues,
        Action<ModelBuilder>? buildModel = null)
    {
        var stateManager = CreateStateManager(buildModel ?? BuildJobModel);

        var internalEntry = stateManager.GetOrCreateEntry(job);
        internalEntry.SetEntityState(EntityState.Unchanged);
        var entry = new EntityEntry<Job>(internalEntry);

        var values = entry.CurrentValues;

        if (useSetValues != null)
        {
            var freshJob = new Job { Id = 1, Errors = [] };
            var freshStateManager = CreateStateManager(internalEntry.EntityType.Model);
            var freshEntry = freshStateManager.GetOrCreateEntry(freshJob);
            freshEntry.SetEntityState(EntityState.Unchanged);
            var freshEntityEntry = new EntityEntry<Job>(freshEntry);
            var targetValues = useOriginalValues == null
                ? freshEntityEntry.CurrentValues.Clone()
                : useOriginalValues.Value
                    ? freshEntityEntry.OriginalValues
                    : freshEntityEntry.CurrentValues;

            switch (useSetValues.Value)
            {
                case SetValues.Object:
                    targetValues.SetValues(job);
                    break;
                case SetValues.Dictionary:
                    targetValues.SetValues(ToDictionary(job, internalEntry.EntityType));
                    break;
                case SetValues.PropertyValues:
                    targetValues.SetValues(values);
                    break;
            }

            values = targetValues;
        }

        return (Job)values.ToObject();
    }

    private static Dictionary<string, object?> ToDictionary(object obj, ITypeBase structuralType)
    {
        var dict = new Dictionary<string, object?>();
        var complexPropertyNames = new HashSet<string>();

        foreach (var complexProperty in structuralType.GetComplexProperties())
        {
            complexPropertyNames.Add(complexProperty.Name);
            var pi = obj.GetType().GetProperty(complexProperty.Name);
            if (pi == null)
            {
                continue;
            }

            var value = pi.GetValue(obj);
            if (value == null)
            {
                dict[complexProperty.Name] = null;
            }
            else if (complexProperty.IsCollection && value is IList list)
            {
                var items = new List<Dictionary<string, object?>?>();
                for (var i = 0; i < list.Count; i++)
                {
                    items.Add(list[i] == null ? null : ToDictionary(list[i]!, complexProperty.ComplexType));
                }

                dict[complexProperty.Name] = items;
            }
            else if (!complexProperty.IsCollection)
            {
                dict[complexProperty.Name] = ToDictionary(value, complexProperty.ComplexType);
            }
        }

        foreach (var pi in obj.GetType().GetProperties())
        {
            if (!complexPropertyNames.Contains(pi.Name) && !dict.ContainsKey(pi.Name))
            {
                dict[pi.Name] = pi.GetValue(obj);
            }
        }

        return dict;
    }

    #endregion

    #region Model

    private class Job
    {
        public int Id { get; set; }
        public string? Name { get; set; }
        public RootJobError? Error { get; set; }
        public List<RootJobError> Errors { get; set; } = null!;
    }

    // Change these to structs once #31411 is fixed
    private class RootJobError
    {
        public string? Code { get; set; }
        public string? Message { get; set; }
        public JobError? InnerError { get; set; }
        public List<JobError> InnerErrors { get; set; } = null!;
    }

    private class JobError
    {
        public string? Code { get; set; }
        public string? Message { get; set; }
        public LeafJobError? InnerError { get; set; }
        public List<LeafJobError> InnerErrors { get; set; } = null!;
    }

    private class LeafJobError
    {
        public string? Code { get; set; }
        public string? Message { get; set; }
    }

    private class Order
    {
        public int Id { get; set; }
        public List<OrderLine> Lines { get; set; } = null!;
    }

    private class OrderLine
    {
        public string? Product { get; set; }
        public int Quantity { get; set; }
        public Discount Discount { get; set; } = null!;
    }

    private class Discount
    {
        public string? Code { get; set; }
        public int Percent { get; set; }
    }

    private class OrderDto
    {
        public int Id { get; set; }
        public List<OrderLineDto> Lines { get; set; } = null!;
    }

    private class OrderLineDto
    {
        public string? Product { get; set; }
        public int Quantity { get; set; }
        public DiscountDto Discount { get; set; } = null!;
    }

    private class DiscountDto
    {
        public string? Code { get; set; }
        public int Percent { get; set; }
    }

    private class SimpleEntity
    {
        public int Id { get; set; }

        public string? Name { get; set; }

        public IEnumerable<RelatedEntity> RelatedEntities { get; set; } = null!;
    }

    private class RelatedEntity
    {
        public int Id { get; set; }

        public int? SimpleEntityId { get; set; }

        public SimpleEntity? SimpleEntity { get; set; }

        public string? Name { get; set; }
    }

    private class ComplexGetterOwner
    {
        private ComplexGetterDetail? _detail;

        public int Id { get; set; }
        public int DetailGetterCalls { get; private set; }

        public ComplexGetterDetail? Detail
        {
            get
            {
                DetailGetterCalls++;
                return _detail;
            }
            set => _detail = value;
        }
    }

    private class ComplexGetterDetail
    {
        public int Value { get; set; }
        public ComplexGetterNested? Nested { get; set; }
    }

    private class ComplexGetterNested
    {
        public int Value { get; set; }
    }

    private class ComplexSetterOwner
    {
        private ComplexSetterDetail _detail = new();

        public int Id { get; set; }
        public int DetailSetterCalls { get; private set; }

        public ComplexSetterDetail Detail
        {
            get => _detail;
            set
            {
                DetailSetterCalls++;
                _detail = value;
            }
        }
    }

    private class ComplexSetterDetail
    {
        public int Value { get; set; }
        public List<ComplexSetterItem> Items { get; set; } = [];
    }

    private class ComplexSetterItem
    {
        public int Value { get; set; }
    }

    #endregion
}
