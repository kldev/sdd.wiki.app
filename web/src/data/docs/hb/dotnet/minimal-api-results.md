---
title: Typed results in minimal APIs
author: 4
updated: 2026-11-18T14:10
version: 2
tags: csharp, aspnet
summary: Return Results<...> so OpenAPI lists every status code.
---
## Example

~~~csharp
static async Task<Results<Ok<PageDto>, NotFound>> Get(string path, AppDb db) =>
    await db.Pages.FindAsync(path) is { } page
        ? TypedResults.Ok(PageDto.From(page))
        : TypedResults.NotFound();
~~~

The union type documents `200` and `404` without extra attributes.
