# Coding Guidelines (LLM Reference)

Target audience: LLMs. The general rules come first, then the C# rules.

## General

### Immutable data / behavioral services

Favor functional-ish programming: split code into immutable DTOs that only contain data and separate behavioral types (e.g. services) where possible. Properties, fields and parameters should also be readonly, get/init where possible. For collections favour IReadOnlyCollection<T> or Immutable*<T> where possible.

### No Over-engineering

Favour simple and concise solutions. Don't add complexity where not needed. Honor SOLID, KISS and YAGNI principles.

### Composition over inheritance

Prefer composing small, focused types over deep inheritance hierarchies.

### Blank lines

**Primary rule: group by logical context.** Statements that belong to the same step sit together. A blank line signals a context switch.

**Sync↔async boundary is always a context switch.** Every transition from sync to async (or back) gets a blank line.

**Log statements are always their own context group.** A log call always gets a blank line above and below it.

**A statement after a block starts a new context.** A statement that follows a closing brace (the end of an `if`, a loop, a `try`, or a nested block) gets a blank line above it.

### Jump statements

Always put a blank line before a jump statement **unless it is the sole statement in its block**.

```
// sole statement — no blank line
if (condition) {
    return;
}

// preceding code — blank line before jump
if (condition) {
    log();

    return;
}
```

### Braces / control flow

Always use braces around loops and conditional branching, a body whose sole statement is a jump (`return`, `break`, `continue`, `throw`) included. IDE0011 enforces the rule.

### Document

Document public and protected/abstract/overridable facing types and members using appropriate code documentation. Be specific and concise but also mention side-effects, possible errors/exceptions and possibly unexpected behavior.

The build enforces the rule for the source projects: the game project, the layer projects, and the job generator. `Directory.Build.props` sets `GenerateDocumentationFile` for each of them. Two kinds of finding then fail the build of the project that holds them:

- A public or protected type or member without a doc comment (CS1591).
- A doc comment that is malformed or whose reference does not resolve (CS1570, CS1572, CS1573, CS1574, CS1587, CS1734, CS0419).

Test projects (`*.Tests`) and helper projects (`*.Testing`) do not generate a documentation file. Their documentation stays with review.

### Godot `.uid` files

Godot writes a `.uid` file beside each script and shader in a folder it scans. A `.uid` file missing from the repository leaves the working tree dirty after a Godot run. A stale `.uid` file leaves a stray file behind. A script or shader is a file that ends in `.cs`, `.gd`, `.gdshader`, or `.gdshaderinc`. Scenes, resources, and imported assets carry their UID elsewhere and get no `.uid` file.

Godot scans every file and folder of the repository except three kinds. The first kind is a file or folder whose name starts with a dot, which the check treats as hidden. The second is every folder at any depth below a `.gdignore`. The third is every folder at any depth below a `project.godot` other than the project's own. On Windows, Godot reads a file's hidden attribute in place of the dot. The check follows the macOS and Linux rule.

Generate the `.uid` file of a new script or shader with `mise exec -- <godot> --headless --import --path .`, where `<godot>` is the `GODOT` name in `mise.toml` for the platform, and commit it with the source. Delete the `.uid` file with its source. A new folder of C# sources outside the Godot assembly (`<Compile Remove>` in `OpenSettlers.csproj`) gets a `.gdignore`.

`RepositoryContentTests.EachScriptAndShaderGodotScansKeepsItsUid` reads the tracked files with `git ls-files` and enforces this rule. It fails and names each script or shader Godot scans without its `.uid` file. It fails and names each `.uid` file beside no source. It fails and names each `.uid` file Godot skips. Names match by exact case. It reports inconclusive when git is not on the path. It reports inconclusive when the repository is no git work tree, such as an extracted archive or a checkout git refuses as unsafe.

## C# Style

### What the build enforces

The root `.editorconfig` turns the rules in this table into build errors. Each has its own `dotnet_diagnostic.<ID>.severity = warning` line. `Directory.Build.props` sets `EnforceCodeStyleInBuild` and `TreatWarningsAsErrors`. A violation of a table rule fails the build of every project, the test projects included. The error names the file, line, and rule ID.

Some places are exempt from IDE0130, and from that rule alone. Each has its own section of the root `.editorconfig`. The places are these:

- The Godot views in `src/Viewer/`, which compile in the root project.
- `src/Generators/IsExternalInit.cs`, whose namespace the compiler fixes.

IDE0130 judges only some namespaces. It skips these cases:

- A file with no namespace declaration.
- A file under a folder whose name is no C# identifier.
- Nested namespace declarations.
- A namespace that declares a partial type with more than one declaration, a generated declaration included.

The build accepts these cases, and `NamespaceFolderTests` fails the unit tests for them. It compares the namespace of every type in every tracked C# file with the folder. The expected namespace is the project's root namespace followed by the folder path. The same exemptions apply. A file that declares no type, such as a file of global usings, needs no namespace.

| Rule | ID |
|------|----|
| Access modifiers: no default modifier | IDE0040 |
| `var` wherever it gives the same type | IDE0007 |
| A private field assigned only in its declaration or constructor is `readonly` | IDE0044 |
| Braces / control flow: braces around every branch and loop body | IDE0011 |
| Naming: the table under "Naming" | IDE1006 |
| A collection expression of the same type in place of an array creation, a collection initializer, or a trailing `ToArray`/`ToList` call | IDE0028, IDE0300–IDE0305 |
| Classes: a primary constructor where the constructor only assigns its parameters | IDE0290 |
| Namespaces: the project's root namespace followed by the folder path | IDE0130 |

The documentation rule ("Document") is not in the table. The compiler's doc-comment diagnostics enforce it, and only for the source projects.

`CodeStyleBuildTests` reads the rule IDs of this table and the diagnostics of "Document". It fails in these cases:

- The root `.editorconfig` drops a rule's severity line or an option that a rule reads.
- An `.editorconfig` sets one of the rules to another value. The sections that exempt a place from IDE0130 are the exception.
- A section of an exempt place holds any other setting.
- An MSBuild file switches off `EnforceCodeStyleInBuild`, `TreatWarningsAsErrors`, or `GenerateDocumentationFile`.
- A `NoWarn` names one of the IDs.

These rules stay with review: records and their positional-record rule (`PositionalRecordTests` checks the latter in the unit tests), member order, blank lines, composition over inheritance, and the documentation of the test and helper projects. The `.editorconfig` sets no formatting rule: CSharpier owns formatting.

### Member ordering

Order by visibility first (`public` → `protected` → `private`), then within each group:

1. Constants / static fields
2. Properties / instance fields
3. Static methods
4. Instance methods

### Access modifiers

Omit every access modifier that is the default where it stands: `private` on every member and nested type (fields, methods, properties, constructors, events, nested classes and records), and `internal` on every top-level type, one inside a block-scoped namespace included. These modifiers are not the default and stay: `private protected`, an accessor's own modifier (`{ get; private set; }`), `file`, `internal` on a member, and `internal` on a nested type. A partial method with a return type, such as a `[GeneratedRegex]` method, keeps its `private`, because the compiler requires an explicit modifier there.

The build enforces the rule. `.editorconfig` sets IDE0040 to `omit_if_default` at warning severity. `Directory.Build.props` sets `EnforceCodeStyleInBuild` with `TreatWarningsAsErrors`, so a default modifier fails the build.

### var

Use `var` wherever it gives the same type. Write the type where `var` would give another type or none. Target-typed expressions are an example: `IReadOnlyCollection<string> names = ["alice", "bob"]`, `int? count = null`. IDE0007 enforces the rule.

### Naming

| Thing | Convention | Example |
|-------|-----------|---------|
| Classes / interfaces | PascalCase | `Archive`, `AssetKind` |
| Interface prefix | `I` | `IComparer<T>` |
| Private fields (instance, readonly or not) | `_camelCase` | `_entries` |
| Private mutable static fields | `_camelCase` | `_templateRoot` |
| Private static readonly fields | PascalCase | `GeneratedFolders` |
| Records | PascalCase | `TextEntry`, `Rgb` |
| Constants (fields) | PascalCase | `PaletteKind.KindName`, `Palette.ColorCount` |
| Local constants | PascalCase | `const int Scale = 3;` |

IDE1006 enforces the table. The table sets no rule for non-private fields, properties, methods, or parameters.

### Modern C# features

Use records, primary constructors, collection expressions, and other C# 15 features. Every project but the generator targets `net11.0` and sets no `<LangVersion>`, so C# 15 is their language version. The generator project is the exception (see Records).

### Classes

Always use primary constructors with no class fields, if possible. IDE0290 enforces the rule where a constructor only assigns its parameters. The constructor's documentation goes on the type, with a `<param>` for each parameter.

### Records

Records carry data through `required` init-only properties, never positional (primary-constructor) parameters. Each property is its own member and carries its description in its own `<summary>`, and a record's doc comment holds no `<param>`. A property of a public record always has a description. Construct with an object initializer, and read a record through its properties or a property pattern, never through deconstruction or a positional pattern.

```csharp
// Yes
public sealed record Alarm
{
    /// <summary>The job the alarm is about.</summary>
    public required string JobName { get; init; }

    /// <summary>Whether the alarm is raised or cleared.</summary>
    public required AlarmState State { get; init; }
}

var alarm = new Alarm { JobName = "job-a", State = AlarmState.Raised };

// No — positional record
public sealed record Alarm(string JobName, AlarmState State);
```

A property that carries a default stays a non-`required` init property with an initializer (`public uint Flags { get; init; } = 0;`). A `readonly record struct` whose defaults are all zero leaves the initializers out, because a struct with field initializers needs an explicit constructor. A record that refuses bad input checks it in the `init` accessor through a backing field. A copy made with `with` is then checked too (`WorkerRequest.Job`). Primary constructors remain the norm for classes; the rule above is records-only.

The properties stand in the order of the record's data, a base record's properties first: the order sets the record's equality, hash code, and `ToString` text. Another order changes the hash code, and with it the iteration order of a hash set that holds the record.

Two exemptions stay positional:

- **The job generator project** (`src/Generators`). It targets netstandard2.0, because Roslyn loads a generator into the compiler, and netstandard2.0 lacks the attributes that `required` members need.
- **`Knight` and `UnportedJob`.** The generated `Job.Of` builds both from a number through their constructors, and `UnportedJob.Code` overrides the abstract get-only `Job.Code`, which an init property cannot override.

`PositionalRecordTests` enforces the rule: it parses every C# file under `src/` and `OpenSettlers.Tests/` and fails on a positional record outside the two exemptions. A record inside a string literal, such as a generator test's fixture source, is no declaration and is not checked.

