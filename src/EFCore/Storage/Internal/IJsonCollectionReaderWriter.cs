// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

namespace Microsoft.EntityFrameworkCore.Storage.Internal;

/// <summary>
///     Implemented by the reader/writers for collections of primitive elements, so that the type of collection they create when
///     reading can be checked.
/// </summary>
internal interface IJsonCollectionReaderWriter
{
    Type CollectionType { get; }
}
