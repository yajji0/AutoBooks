# AutoBooks – Agent Instructions

## How to present code

Every time you show a code snippet, follow it with these four bullet points:

- **What it does** — one or two sentences describing the behaviour.
- **Why this approach** — why it was chosen over the alternatives.
- **Downsides** — the honest limits or trade-offs.
- **What might break in AutoBooks** — where it plugs into this app (ASP.NET Core MVC, MongoDB, Razor views, Tailwind) and what to watch out for when integrating it.

Keep the whole explanation student-level and concise: one or two sentences per section, plain language, no unnecessary jargon.

- **No comments in code.** Every snippet is written without `//`, `/* */`, XML doc comments or HTML comment annotations. Any explanation goes in the surrounding prose bullets instead.

## Project notes

- ASP.NET Core MVC on .NET 10, MongoDB via `MongoDB.Driver`, Tailwind CSS.
- Data access goes through `Data/MongoDBContext.cs`; models live in `Models/`.
- Code style in this repo uses explicit `[BsonElement]` mappings and `_camelCase` private fields.
