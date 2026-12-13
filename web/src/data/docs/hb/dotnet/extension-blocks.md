---
title: C# 14 extension blocks
author: 4
updated: 2026-12-04T10:40
version: 3
tags: csharp, dotnet
summary: Group extension members by receiver with the extension keyword.
---
## The syntax

~~~csharp
public static class StringExtensions
{
    extension(string value)
    {
        public bool IsBlank() => string.IsNullOrWhiteSpace(value);
    }
}
~~~

Callers do not change: `name.IsBlank()` works as before.

## Our rules

- One block per receiver type.
- Keep constants and plain static helpers outside the block.
- Return `void` when nobody chains the call.
