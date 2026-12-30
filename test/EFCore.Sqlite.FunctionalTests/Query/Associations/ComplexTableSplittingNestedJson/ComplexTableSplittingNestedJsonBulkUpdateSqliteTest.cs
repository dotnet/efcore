// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Query.Associations.ComplexTableSplittingNestedJson;

public class ComplexTableSplittingNestedJsonBulkUpdateSqliteTest(ComplexTableSplittingNestedJsonSqliteFixture fixture, ITestOutputHelper testOutputHelper)
    : ComplexTableSplittingNestedJsonBulkUpdateRelationalTestBase<ComplexTableSplittingNestedJsonSqliteFixture>(fixture, testOutputHelper);
