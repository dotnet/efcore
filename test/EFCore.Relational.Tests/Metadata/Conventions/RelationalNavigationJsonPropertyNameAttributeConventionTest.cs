// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore.Metadata.Internal;

namespace Microsoft.EntityFrameworkCore.Metadata.Conventions;

public class RelationalNavigationJsonPropertyNameAttributeConventionTest
{
    [Fact]
    public void JsonPropertyNameAttribute_on_navigation_field_is_applied_when_backing_field_changes()
    {
        var modelBuilder = FakeRelationalTestHelpers.Instance.CreateConventionBuilder();
        var container = modelBuilder.Entity<JsonOwner>().OwnsOne(e => e.Container);
        container.ToJson();
        var nested = container.OwnsOne<JsonOwned>("_nested");
        var navigation = (Navigation)container.OwnedEntityType.FindNavigation("_nested")!;

        nested.OwnedEntityType.SetJsonPropertyName(null);
        ((Model)modelBuilder.Model).ConventionDispatcher.OnNavigationFieldChanged(
            navigation.Builder,
            navigation.FieldInfo,
            oldFieldInfo: null);

        Assert.Equal("custom_nested", nested.OwnedEntityType.GetJsonPropertyName());
    }

    private class JsonOwner
    {
        public int Id { get; set; }

        public JsonContainer Container { get; set; } = null!;
    }

    private class JsonContainer
    {
#pragma warning disable CS0169, CS0649 // Field is not used or assigned to outside of EF
        [JsonPropertyName("custom_nested")]
        private JsonOwned? _nested;
#pragma warning restore CS0169, CS0649 // Field is not used or assigned to outside of EF
    }

    private class JsonOwned
    {
    }
}
