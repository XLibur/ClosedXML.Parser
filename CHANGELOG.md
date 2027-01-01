# Changelog

All notable changes to XLibur.ClosedXML.Parser are recorded here. The Publish Release
workflow rolls the Unreleased section into a dated version heading, so add an entry
under Unreleased with each change. A version opens with a one-paragraph summary and
groups its entries by the area of the library they touch, each area by Added, Changed
or Fixed.

## Contents

- [Unreleased](#unreleased)
- [v5.5.1](#v551---2027-01-01)
- [v5.5.0](#v550---2026-12-28)
- [v5.4.0](#v540---2026-12-23)
- [v5.3.0](#v530---2026-12-16)
- [v5.2.0](#v520---2026-11-03)
- [v5.1.1](#v511---2026-11-01)
- [v5.1.0](#v510---2026-11-01)
- [v5.0.2](#v502---2026-09-26)
- [v5.0.1](#v501---2026-09-25)
- [v5.0.0](#v500---2026-09-16)
- [v4.0.0](#v400---2026-09-13)
- [v3.1.0](#v310---2026-09-13)
- [v3.0.0](#v300---2026-09-13)

## Unreleased

## v5.5.1 - 2027-01-01

### Formula parsers

#### Fixed

- The parser takes `#REF!` after the intersection operator, as in `COUNT(#REF! #REF!)` and `SUM(A1:B2 #REF!)`
  ([#111](https://github.com/XLibur/ClosedXML.Parser/issues/111)). Excel writes such a formula when it deletes the cells
  of the right operand, and opens a file that has one. The lexer read the space and the `#` as the spill operator. For the
  same reason, a formula that starts with a space and an error, such as ` #N/A`, was refused, and is now taken. Another
  error than `#REF!` after the operator, as in `A1 #N/A`, is still refused, as in Excel.

## v5.5.0 - 2026-12-28

### Formula parsers

#### Added

- `FormulaKey.TryWriteA1` writes a key that is the same for a formula filled down or right, so a caller can parse such a
  formula once. It uses the lexer alone and takes about a third of the time of a conversion to R1C1.
  ([#106](https://github.com/XLibur/ClosedXML.Parser/issues/106))
- `FormulaParser.TryCellFormulaA1` and `TryCellFormulaR1C1` parse a formula that can be wrong, and
  `FormulaConverter.TryToR1C1`, `TryToA1`, `TryModifyA1` and `TryModifyR1C1` convert or modify one. A refused formula
  is a result, a `ParsingError` with the message and the position of the `ParsingException`, and no exception is thrown.
  ([#106](https://github.com/XLibur/ClosedXML.Parser/issues/106))
- `ReferenceArea.HasTwoCorners` says whether a reference was written with two corners. It tells `A1:A1` from `A1`, which
  have the same cells and are still equal. ([#106](https://github.com/XLibur/ClosedXML.Parser/issues/106))

#### Changed

- A formula with non-ASCII text, such as a Cyrillic or a Japanese sheet name, is lexed about as fast as an ASCII one.
  The lexer looked up each non-ASCII character by a search through the ranges of a state, and now finds it in the
  same table as an ASCII character. A parse of such a formula takes about half the time it took.
- The first parse in each reference style allocates about 90 KB, where it allocated about 320 KB, and is several
  milliseconds faster. The lexer table is stored finished in the assembly, where it was built from the table Rolex
  generates. ([#106](https://github.com/XLibur/ClosedXML.Parser/issues/106))

### Sheet names and quoting

#### Added

- `NameUtils.AppendSheetPrefix` and `NameUtils.AppendSheetRangePrefix` write the prefix of a sheet or a 3D reference as
  the library writes it, with its quotes, workbook index and `!`.
  ([#106](https://github.com/XLibur/ClosedXML.Parser/issues/106))

#### Changed

- The first check of a sheet name in a process allocates next to nothing, where it allocated about 49 KB, and is about
  2 ms faster. The tables that say which characters need quotes are read from the data of the assembly, where they
  were copied into two arrays.

## v5.4.0 - 2026-12-23

### Formula parsers

#### Added

- `IAstFactory.FunctionSpan` receives the arguments of a function as a span, for a factory that doesn't keep them.
  The parser calls it for a function without a sheet or a book prefix. It has a default implementation that calls
  `Function` with an array, so a factory that doesn't implement it works as before. For a factory that
  implements it, the parser allocates no argument array for such a call.

#### Changed

- A process that reads formulas in one reference style builds the lexer table of that style only. The first parse
  allocates about 305 KB where it allocated about 629 KB.
- Reading a sheet prefix such as `Sheet1!` trims whitespace only when the prefix doesn't end at its `!`, which
  saves about 1 ns of the about 20 ns the read takes.
- A number written with up to 15 digits and nothing else, such as `100`, is read without `double.Parse`. A parse of
  a formula from the data sets is about 4% faster.

### Formula modification and conversion

#### Changed

- A conversion or a modification reuses its edit list and its text buffer from one formula to the next on a
  thread. Over the formula samples of the data sets, a conversion to R1C1 allocates 200 B where it allocated
  534 B (Enron), and 224 B where it allocated 569 B (EUSES). It is about 14% and 9% faster.

## v5.3.0 - 2026-12-16

### Formula parsers

#### Changed

- A parse is about twice as fast, and a conversion between A1 and R1C1 about 40% faster
  ([#91](https://github.com/XLibur/ClosedXML.Parser/issues/91)). The lexer finds the next state for an ASCII
  character in a table, where it searched the ranges of each transition, and lexes a formula 3 to 4 times as fast.
  The parser reads the binary operators in one loop by precedence climbing, where it called a method for each
  level of precedence. A string, a name, a sheet name or a column name of a table is read without a scratch buffer
  when it has no escaped quote, and a name read again on the same thread gives the same string. A conversion or a
  modification writes the formula once, from a list of its edits, where each node built its text from the text of
  its children. Over the formula samples of the data sets, a parse that builds no tree takes 301 ns where it took
  642 ns (Enron) and 358 ns where it took 681 ns (EUSES), and allocates 31 B where it allocated 47 B, and 45 B
  where it allocated 62 B. A conversion to R1C1 takes about 650 ns and allocates 534 B where it took 1,055 ns and
  901 B (Enron), and about 710 ns and 569 B where it took 1,177 ns and 1,050 B (EUSES). The parsers and the
  converter give the same result as before.
- A parse checks whether a called function is built in about three times as fast. The check upper-cased the name
  and searched the table of built-in names on each call, about 57 ns; a thread now keeps the answer for the names it
  checked last, so a name checked again costs about 18 ns. Over the Enron sample, a parse is a few percent faster.
- A parse of an A1 formula with no column span, such as `A:B`, skips the search for a `LET` name or a `LAMBDA`
  parameter before a cell, e.g. the `r` of `r:A3`. The search checked each pair of tokens on every parse and took
  about 3.5% of the time of a parse; looking for a span first halves that.

#### Fixed

- Both parsers take a call of a user function as an operand of the range, the intersection and the union
  operators, and take a call of its result, as Excel 16 does
  ([#85](https://github.com/XLibur/ClosedXML.Parser/issues/85)). A user function is any function that is no
  built-in function: a VBA or add-in function, a `LAMBDA` in a defined name, `_xlfn.FOO`, `_xludf.foo`, or a
  function behind a sheet or a book prefix, e.g. `Sheet1!foo`. `SUM(foo(A1):B3)`, `SUM(myLam(A1) B1:B3)`,
  `foo(A1),B3`, `SUM(foo(A1)#:B3)` and `SUM(foo(A1)(1):B3)` parse. A built-in function that returns a value is
  neither, so `SUM(SUM(A1):B3)` and `SUM(A1:A3)(1)` are refused, as in Excel. The call of `SUM(A1:A3)(1)` used to
  parse. The parsers tell the two apart by a table of the built-in functions, generated from the function lists in
  `FormulaLexer.g4`.
- Both parsers take the implicit intersection operator `@` before any operand, not only before a reference
  (XLibur [#1330](https://github.com/XLibur/XLibur/issues/1330)). `@SEQUENCE(2)`, `SUM(@SEQUENCE(3))`,
  `@{1,2}`, `@1`, `@-A1:A3`, `@(A1:A3+1)` and `@LAMBDA(x,x)(A1:A3)` were refused with an unexpected token;
  Excel 16 accepts each, and a file stores it as `_xlfn.SINGLE(...)`. `@` binds as tightly as the unary
  minus, so `@SEQUENCE(2)+1` is `(@SEQUENCE(2))+1`. Before a reference, its operand is still the rest of the
  intersection. The implicit intersection can be a reference whatever its operand, so as in Excel, a union can
  follow it and it can be an operand of a reference operator: `(@1,B1)`, `(A1,@1)`, `A1:@1` and `(@1) C1`
  parse, and `(@1,2)`, `@1 A1`, `@SEQUENCE(2):A1` and `A1:@1 B1` don't. A sign after `@` takes a union outside
  of an argument list, so `@-A1,B1` is `@(-(A1,B1))`.
- Both parsers take a call of `XLOOKUP`, `TAKE`, `DROP`, `IFS`, `SWITCH`, `LET`, `LAMBDA`, `REDUCE`,
  `TRIMRANGE` and `SINGLE` as an operand of the range, the intersection and the union operators, with or without
  the `_xlfn.` prefix, and `_xlfn.ANCHORARRAY`, as they took `INDEX`, `OFFSET`, `INDIRECT`, `CHOOSE` and `IF`
  (XLibur [#1356](https://github.com/XLibur/XLibur/issues/1356)). Excel 16 takes
  `SUM(XLOOKUP(1,A1:A3,B1:B3):XLOOKUP(3,A1:A3,B1:B3))` and refuses every other built-in function there, e.g.
  `FILTER`, `SORT` and `CHOOSECOLS`. The result of a call such as `LAMBDA(x,x)(A1)` is such an operand too.
  `data/excel/reference-operands.csv` records Excel 16 on 423 formulas, and a test checks both parsers against it.
- Both parsers take `@` after a reference in braces or a spill, joined by a space, e.g. `(A1:A3) @B1` and
  `A1# @B1`, as Excel 16 does ([#84](https://github.com/XLibur/ClosedXML.Parser/issues/84)). The space was in the
  `) ` or `# ` token, so neither parser saw the intersection operator.
- A reference in braces followed by an argument list is a call, as Excel reads `(A1)(2)`. The recursive
  descent parser refused it.
- The ANTLR grammar reads `A1:A3` as one area, as the recursive descent parser does, not as the range of `A1`
  and `A3`. A test builds the tree of the ANTLR parser and compares it to the tree of the recursive descent parser.
- The recursive descent parser refuses a formula with a `ParsingException` when the stack of the thread runs low,
  not only past 256 levels of nesting ([#86](https://github.com/XLibur/ClosedXML.Parser/issues/86)). A Debug
  build under net8.0 ran out of a 1 MB stack at 239 levels of an argument, and a smaller thread runs out sooner.
  The stack overflow took down the process, and a caller can't catch it.

### Packaging and tooling

#### Changed

- The package targets `net8.0`, `net10.0` and `net11.0`, where it targeted `net8.0` alone
  ([#90](https://github.com/XLibur/ClosedXML.Parser/issues/90)). A consumer on .NET 10 or .NET 11 gets a build
  for its runtime, and the tests run each build on its own runtime. The minimum is still .NET 8. The repository
  builds with the .NET 11 SDK, and CI requires the tests to pass on .NET 11.

## v5.2.0 - 2026-11-03

### Formula parsers

#### Added

- `ParsingException.Position` exposes the zero-based char offset into the input where parsing stopped
  ([#77](https://github.com/XLibur/ClosedXML.Parser/issues/77)). It is the offset the message names, so a
  caller reads it as data instead of parsing the text; the message is unchanged. A refusal with no more
  precise place, such as `ReferenceParser.ParseA1` of a whole text, reports 0.

#### Changed

- The lexers read the flat `int[]` table that a current Rolex emits instead of an object graph of `DfaEntry` and
  `DfaTransitionEntry` ([#69](https://github.com/XLibur/ClosedXML.Parser/issues/69)). The tables came from a
  2020 build of Rolex with two hand patches, the only build whose output matched; they now come from a build
  of the [jafin/Rolex](https://github.com/jafin/Rolex) fork, which carries those fixes, and a table takes under
  a second to generate. The generated source is about 45 percent smaller, each table is one array instead of
  some 1,350, and lexing a formula took less time on a short, three-iteration BenchmarkDotNet run
  (`FormulaShapeBenchmarks.Lex`: each of the 13 shapes at 0.74 to 0.82 of the old time, same allocations;
  treat the figure as indicative, not as a measurement). The sweep of every short input against the ANTLR
  lexer passes with no known differences.

#### Fixed

- The lexers no longer read a bracket holding only spaces, `[ ]`, as a structured reference
  ([#69](https://github.com/XLibur/ClosedXML.Parser/issues/69)). The grammar refuses it, and so did the
  parser, but the lexer emitted it as a table reference token first. The cause was in Rolex, the generator
  of the lexer tables: its `?` let a skipped group keep the loop it ends in, so `(ab*)?a` accepted `ba` and
  the column name `(X Y*)? X` accepted a leading space. The generator carries the fix, and the
  tables are regenerated. The table-reference rule is where this was found; the sweep and the test suite show
  no other rule reading differently, but the sweep covers short inputs only. The parser refused the token
  anyway, so no formula that parsed before parses differently, and the lexer now agrees with ANTLR on every
  short input the sweep covers.

## v5.1.1 - 2026-11-01

### Formula parsers

#### Changed

- The parser refuses a structured reference to a table whose name starts like an R1C1 reference
  ([#70](https://github.com/XLibur/ClosedXML.Parser/issues/70),
  [#71](https://github.com/XLibur/ClosedXML.Parser/issues/71)): `c[a:c]`, `C2x[a]`, `R5Z[a]` and `[1]!R2D2[a]`
  now throw a `ParsingException` saying the name doesn't name a table. Excel refuses such a table name
  (`c`, `r`, `rc`, `C2`, `C2x`, `R5Z`, `R2D2` all fail in the Table Name box, while `Cx` is accepted), and a
  table name can't be quoted, so the reference could not be written in R1C1: `c[` reads as the relative
  column `C[`. Before, the A1 parser took the name and the formula then failed to convert to R1C1 or to
  parse back. A formula that used such a name did not come from Excel.
- The A1 parser reads a name that is also a valid column as an operand of the range operator when a cell
  follows the colon (XLibur [#870](https://github.com/XLibur/XLibur/issues/870)): `LET(r,A1,SUM(r:A3))` and
  `LAMBDA(x,x:B3)(A1)` now parse as the name, the range operator and the cell. The lexer read the longest
  token, the column span `r:A`, and left `3` over, so the formula was refused. A column span needs a column
  after the colon, so a span followed straight on by digits can only be a name and a cell. A span after a
  sheet prefix (`Sheet1!A:B3`) is still refused.

## v5.1.0 - 2026-11-01

### Formula parsers

#### Added

- Both parsers read a call of the value of an expression, such as `LAMBDA(x,x*2)(3)`
  ([#66](https://github.com/XLibur/ClosedXML.Parser/issues/66)). The target is a function call or an
  expression in braces, or a reference function that can pick a lambda (`IF`, `CHOOSE`), and argument lists can
  follow one another (`f(1)(2)`). The brace of the
  argument list must follow the target without whitespace, because `(A1) (B1)` is an intersection.
  This is a breaking change: `IAstFactory` has a new `ExpressionCall` member, and the AST has an
  `ExpressionCallNode` whose first child is the target and the rest are the arguments.

## v5.0.2 - 2026-09-26

### Formula parsers

#### Changed

- A parse allocates only what the factory keeps
  ([#64](https://github.com/XLibur/ClosedXML.Parser/issues/64)). Each parse used to allocate a
  parser, a token list that grew as the lexer filled it, and a growable list for the arguments of
  each function call, and the caller kept none of them except the argument list. A thread now keeps
  one parser and its token list for the next parse, and the factory gets the arguments of a call in
  an array of their count. Over the formula samples of the data sets, a parse that builds no tree
  allocates 47 B where it allocated 406 B (Enron) and 62 B where it allocated 473 B (EUSES), and a
  parse to the AST of *ClosedXML.Parser.Ast* 334 B where it allocated 694 B, and 401 B where it
  allocated 813 B. A parse is also about 7% faster. A factory that parses another formula while it
  builds a node gets a parser of its own, so nesting is still safe. The parser a thread keeps holds
  on to nothing the caller passed, and doesn't keep room for more than 256 tokens or arguments.
  The factory's argument parameter is still an `IReadOnlyList<TNode>`; only a factory that cast it
  to `List<TNode>` would notice, and the factory may keep it, as the parameter now says.

### Standalone reference parsing

#### Changed

- The `ReferenceParser` methods lex into a token list the thread keeps, so reading a reference
  without a sheet allocates nothing where it allocated 104 B, and `TryParseSheetName` allocates
  80 B where it allocated 184 B.

## v5.0.1 - 2026-09-25

### Sheet names and quoting

#### Added

- `NameUtils.ShouldQuoteForCharacters`, which answers whether a name's characters alone call for
  quotes, for the places where a reference-shaped name can't mislead. Behind a book index, as in
  `[1]SO2!A1`, the index has already said a sheet prefix has started, and Excel stores
  `[1]SO2!$DZ$3` bare although it quotes `'SO2'!A1`. The application and the topic of a DDE link,
  as in `R5|tik!'item'`, aren't sheet names. Every writer of a prefix with a book index, the Ast's
  DDE node and the reader ask it.

#### Fixed

- `NameUtils.ShouldQuote` quotes a sheet name for its shape as well as for its characters, as Excel
  does ([#62](https://github.com/XLibur/ClosedXML.Parser/issues/62)). A name that starts with an
  R1C1 reference that has a number, such as `R5Z`, `C05A`, `RC1X` or `R1CX`, was written bare, and
  Excel refused to open a workbook that stored `R5Z!A1`: it reads the reference at the start of the
  name whatever the reference style of the file. Renaming a sheet to such a name through a
  `FormulaModifier` wrote exactly that. A name that is a whole reference, such as `A1`, `XFD1048576`,
  `R1C1`, `R` or `RC`, is quoted too. Unquoted it loads, but Excel stores it quoted. The rule was
  measured against the files Excel writes: `A1B`, `RCX`, `R0X` and `C16385X` stay bare, as they do in
  Excel. Both ends of a 3D reference are judged, so `Jan:PWD1!A1` is written `'Jan:PWD1'!A1`.
  Of the Excel-written formulas in the enron and euses data sets, 1,199 that lost their quotes in a
  conversion now come back exactly as written. The reader still takes such a name bare, because
  workbooks written before this change store it that way. A DDE link is written as before, and the
  Ast node and the formula rewriter write the same text for it.

## v5.0.0 - 2026-09-16

### Packaging and tooling

#### Changed

- **Breaking:** the assembly is named `XLibur.ClosedXML.Parser` and the namespace is
  `XLibur.Parser`, where both were `ClosedXML.Parser` before. The old assembly had the same name and
  strong-name key as the upstream `ClosedXML.Parser`, and the runtime loads one assembly for each
  name, so an application that referenced both ClosedXML and XLibur loaded only one of the two
  parsers. The other library then failed at runtime: ClosedXML threw a `TypeLoadException` because
  its `AstFactory` did not implement `SheetErrorNode`. The two assemblies now load side by side. The
  namespace changed as well, so a project that references both parsers directly can use the types
  of each without an `extern alias`. A consumer replaces `using ClosedXML.Parser` with
  `using XLibur.Parser` and rebuilds. A library built against an earlier version, such as XLibur
  0.600.0, must be rebuilt before it can use this one ([#59](https://github.com/XLibur/ClosedXML.Parser/issues/59)).
  The new `ClosedXML.Parser.SideBySide.Tests` project loads ClosedXML and XLibur in one process to
  keep the two apart.

## v4.0.0 - 2026-09-13

### Formula parsers

#### Added

- `FormulaModifier.ModifySheetRange`, which a formula modification asks about the two sheets a 3D
  reference spans, so deleting the sheet at one end can narrow the reference the way Excel does:
  `SUM(Sheet1:Sheet3!A1)` becomes `SUM(Sheet2:Sheet3!A1)` when `Sheet1` is deleted. Naming the
  sheet that takes over needs tab order, which the parser doesn't hold — it reads a formula, not a
  workbook — so the hook hands both sheets over together and takes back the pair that is left, or
  `null` for a `#REF!`. Its default asks `ModifySheet` about each end on its own and gives up the
  whole reference when either sheet is gone, which is what every modification did before, so an
  existing one answers as it always did. Both names it answers with are held to the same rule a
  rename is, wherever in the pair they are answered: a sheet name no workbook could hold raises an
  `InvalidOperationException`, and so does a range that names no sheets, which is how a `default`
  one reads.

- `RowCol.TryCreate`, which builds a `RowCol` or answers that the arguments don't describe one,
  instead of raising the exception the constructor does. A `FormulaModifier` shifting references is
  the one caller that builds a `RowCol` from a position it worked out itself — `ModifyRef` and
  `ModifyCellFunction` hand one over and take one back — and a reference shifted off a sheet is a
  `#REF!` rather than a mistake, so it needs a way to ask rather than a reason to catch. It reads
  the same rule the constructor does, so the two can't disagree about what a sheet holds. The four
  bounds it is read against, `RowCol.MinRow`, `MaxRow`, `MinCol` and `MaxCol`, are public for the
  same reason, so a caller clamping a shift need not write the numbers out itself.

#### Changed

- **Breaking:** `RowCol` holds a row and a column that a sheet has, and its constructor refuses one
  it doesn't with an `ArgumentOutOfRangeException`. A position — an A1 axis of either type, or an
  absolute R1C1 one — is a row of 1 to 1048576 or a column of 1 to 16384. A relative R1C1 axis is an
  offset from the formula's own cell instead, and the furthest one cell of a sheet can be from
  another is one short of the sheet, so an offset reaches 1048575 rows or 16383 columns either way.
  Those are the bounds the grammar admits, so every reference a formula can be parsed into is still
  held and only a `RowCol` built by hand is refused, which is the breaking part.
  It is also what makes `ToA1` keep the promise of its remarks, that a converted reference out of
  the sheet is looped back into it. The loop adds or subtracts one sheet width once, which is
  enough for every offset the parser produces but not for a wider one built by hand: a column offset
  of 1000000 converted to column 983617, and `int.MaxValue` overflowed to a negative column. Because
  a column above the `XFD` of a sheet can no longer be reached, the letters of one are again written
  through the three a sheet needs rather than the seven the largest `int` spells.

- A quoted sheet name and the item of a dynamic data exchange reference are unescaped in one pass
  over the text they were read from, instead of building the escaped text and replacing in it. The
  old way allocated twice — once for the text as it was written, once for the text with its doubled
  apostrophes collapsed — and threw the first string away. A parse of `Sdemo123|tik!'id1?req?O''BRIEN_STK_SMART_USD'`
  therefore allocates 384 bytes where it allocated 472, and the time it takes is inside the
  run-to-run noise of that shape, which is what a reference this rare was expected to show. Above 256
  characters the scratch space still comes from the heap, so what a long name saves is the pass
  rather than the allocation. `TokenParser.UnescapeTicks` is now the one reader of a doubled
  apostrophe — the two sheets of a range reach it too, once the colon between them has been found —
  so the parser that reads a formula, the one that reads a sheet prefix and the Pratt prototype can
  no longer disagree about what one means.

#### Fixed

- Write a plain `#REF!` when a formula modification deletes the sheet of a sheet error, instead of
  `#REF!#REF!`. A sheet error, `Sheet1!#REF!`, names a sheet whose area is gone; delete that sheet
  too and nothing is left to name, which is why Excel saves such a reference as a plain `#REF!`.
  The rewriter instead wrote the prefix of a deleted sheet and then the error behind it, spelling
  `#REF!#REF!` — the very form it already rewrites back to `#REF!` wherever it reads one, because
  Excel cannot parse it. A rename is untouched: `Sheet1!#REF!` still becomes `Data!#REF!`.

### Lexer and grammars

#### Fixed

- The Pratt prototype's lexer reads a letter from an astral plane as the letter it is, rather than
  refusing every codepoint above `0xFFFF`. The refusal was a netstandard2.0 workaround —
  `CharUnicodeInfo.GetUnicodeCategory` had no overload taking a codepoint there — written into
  shared source without a `#if`, so it applied on both targets. Reading one exposed a second fault
  next to it: both ends of a token's range were taken from the index of the *last* code unit of a
  codepoint, which is a code unit too far for a surrogate pair. An identifier that began with an
  astral letter came back a unit short, and a token standing before one — the `(` of
  `SUM(𐐀A)`, the `+` of `1+𐐀A` — ran a unit into the pair, so its text held a lone high surrogate
  and its range overlapped the token after it. The lexer now records where the current codepoint
  begins and reads both ends from that. Neither fault could be seen before, because nothing could
  start a token with an astral letter and the lexer refused the input as soon as it met one.
  Nothing a caller of this library parses changes, because the lexer that reads a formula is the
  generated one in `Rolex`, whose `NAME` rule always accepted every codepoint from `U+0080`
  up; the tests added alongside pin that live behaviour so the two lexers agree about it.

### Sheet names and quoting

#### Changed

- `IsSheetNameValid` scans for the seven characters a sheet name may never hold through a
  `SearchValues<char>` rather than a `char[]`, which is a vectorised lookup instead of a scan per
  candidate character. It costs about a quarter of what it did — 16.2 ns to 4.2 ns for
  `Jane's sheet`, 14.6 to 4.2 for a 25-character name, 17.4 to 5.4 for `Sheet1` — and allocates
  nothing either way. The char-by-char loop in `IsNameValid` was looked at for the same treatment
  and left alone: it asks `char.IsLetter`, a category test over the whole of Unicode rather than a
  fixed set of characters, and `SearchValues` has nothing to offer it.

### Packaging and tooling

#### Changed

- **Breaking:** the package targets `net8.0` alone, where it targeted `netstandard2.0` and
  `netstandard2.1` before. The minimum framework a consumer needs is therefore .NET 8, and .NET
  Framework, Unity and older Xamarin can no longer use it. Neither netstandard target served a
  consumer this fork has — every project here is net8.0 or later — and the `netstandard2.0` asset
  shipped untested, because a net8.0 reference resolved the `netstandard2.1` one and no test,
  benchmark or fuzz iteration ever loaded the other. The lower target was also the ceiling on the
  one everybody loaded, because the code it could not compile went into shared source without a
  `#if` rather than behind one — see the astral-plane letter above. It cost an implementer twice as
  well, because `netstandard2.0` has no default interface methods and
  each new `IAstFactory` member had to go out as a breaking change. The package now carries one
  `lib/net8.0` folder and no dependencies; the `System.Memory` reference that `netstandard2.0`
  alone needed is gone.

## v3.1.0 - 2026-09-13

### Summary

XLibur.ClosedXML.Parser 3.1.0 is a fix release, and most of it comes out of two new test tools: a
coverage-guided fuzzing harness driven by libFuzzer, and a differential sweep of the two lexers over
every short input from a bracket-and-punctuation alphabet. Structured references take the largest
share. Three items that reached the parser as an `IndexOutOfRangeException` or a
`NotSupportedException` are now read or refused properly, `[:b]` is a column called `:b` rather than
a range with a nameless side, `[a:b:c]` keeps the whole of its second column name, and a structured
reference is written the way the parser reads it: a range of columns keeps its colon, an ordinary
`Table1[Column]` is no longer doubled, and the four characters the grammar escapes are escaped. The
library also holds a sheet name to one rule everywhere. The formula parsers, `ReferenceParser` and a
`FormulaModifier` rename all refuse a name no workbook could hold, including a name that starts or
ends with an apostrophe, instead of building a reference that has no spelling to write it in. An
empty formula now raises the `ParsingException` all four `FormulaConverter` methods document.

### Formula parsers

#### Changed

- Allocate less on the paths that change nothing. A modification that leaves a part of a formula
  alone is the common outcome, and three places allocated anyway: a part nothing changed was copied
  out of the formula through a `StringBuilder` rather than sliced from it, six builders were sized
  with a LINQ `Sum` over an interface list, which boxes an enumerator each time, and the letters of
  an A1 column were built by prepending to a string, one allocation a letter, before being handed
  to a builder the caller already held. Measured over the enron and euses data sets, a sheet rename
  allocates about a quarter less — 678 B to 496 B and 772 B to 575 B a formula — and a conversion
  between reference styles 3 to 8 per cent less. Run times are unchanged.

- Refuse a sheet name no workbook could hold, so `€?:D!A1` and `a?:D!A1` are parse errors rather
  than 3D references. `NameUtils.IsSheetNameValid` already said such a name is illegal, and the
  parser assembled a `Reference3DNode` from it anyway — a node with no spelling in the language:
  writing it asks for quotes, and a quoted name holding a `?` reads back as a DDE item rather than
  as a sheet prefix, so `FormulaConverter.ToR1C1` produced text the library could not read back.
  Two shapes reached the parser, because a sheet name token is narrower than a sheet name: the
  first sheet of a bare 3D reference, which is a `NAME` token and so may hold a `?`, and any name
  longer than the 31 characters a sheet may have. The prefix of a DDE reference is an application
  and a topic rather than a sheet, so it is not held to the rule, and a name of the same text that
  names something other than a sheet is untouched. No formula in the enron or euses data sets reads
  differently.

#### Fixed

- Refuse a formula that nests deeper than 256 levels, instead of taking the whole process down with
  a `StackOverflowException`. The parser descends by recursion and counted nothing, so a formula
  that nested deeply enough ran the stack out — and a stack overflow cannot be caught, so a host
  reading an untrusted workbook died where it should have rejected one formula. Braces cost about
  seven stack frames a level and ran out first, at 378 of them: a formula of 757 characters, well
  inside the 8192 a cell can hold. A chain of unary operators and a chain of arguments reach the
  same end by their own paths, at their own depths. Excel accepts at most 64 levels of nested
  functions, so the limit refuses only formulas no workbook holds, and a formula past it now raises
  a `ParsingException` like any other the parser will not read.

- Read a name, a text or a column name of any length, instead of taking the whole process down with
  a `StackOverflowException`. A scratch buffer was taken from the stack and sized from the token it
  copies, and the grammar puts no length limit on any of the three, so a long enough one ran the
  stack out the same uncatchable way — around a million characters, or half that on a thread pool
  thread, which has a smaller stack. Past 256 characters the buffer now comes from the heap, which
  costs nothing next to the string built from it. The three buffers that copy an error token are
  bounded by the grammar to about twenty characters and keep the stack, as their comments say.

- Name the argument in the exceptions two guards raise. `Token.GetSymbolName` built its
  `ArgumentOutOfRangeException` with the overload that takes a parameter name rather than a
  message, so an unknown symbol read as `Specified argument was out of the range of valid values.
  (Parameter 'Invalid symbol 5.')`. It sits on the path that reports an unexpected token, so it
  degraded every such diagnostic. Two of `ReferenceParser`'s six entry points threw
  `ArgumentNullException` with no argument name at all, three lines from four that pass one,
  leaving a caller that reads `ParamName` with nothing to read.

- Refuse a structured reference with an item that holds nothing but whitespace, `[ ]` or
  `[[#Data], ]`, instead of raising an `IndexOutOfRangeException` from inside the token parser.
  Reading the token peeked one character past its end wherever an item was expected — after the
  opening bracket and after each comma — so three characters of a stored formula came out of the
  parser as an index error rather than as a `ParsingException`. The grammar has no alternative for an empty
  inner reference — a simple column name has to start and end with a non-space — and the ANTLR
  lexer, which is the source of truth, refuses `[ ]` outright. The Rolex lexer still accepts it as
  a whole `INTRA_TABLE_REFERENCE` token, a divergence between the two lexers that outlives this
  fix; the refusal therefore happens when the token is read.

- Read a tick-escaped `#` at the start of a structured reference item as the column name it is,
  `[ '#]`, instead of raising a `NotSupportedException`. A column name escapes a `#` with a tick, so
  such a column has a `#` as its second character — the same shape a keyword has — and the keyword
  reader looked no further than that character. It then found no keyword to match and threw from a
  default arm whose comment says the tokenizer has ruled the case out. The opening bracket is what
  tells the two apart, and both places that look for a keyword ask for it now. `['#]` and `[['#]]`
  were already read correctly; it was only the item after a space or a comma that was not.

- Read a colon with nothing on one side of it as part of a column name rather than as the separator
  of a range, so `[:b]` is a column called `:b`. A colon is an ordinary column character, and the
  two sides of a range are each a column, which cannot be empty — so that is the only reading the
  grammar leaves. Splitting it invented a column with no name, and a column with no name has no
  spelling in the bracketed form a display string is written in: `[[]:[b]]` is not a structured
  reference, so the reference did not survive being written out.

- Read the last column of a simple range to the closing bracket, so `[a:b:c]` is the columns `a` to
  `b:c`. A range has one separator and two columns; stopping the second name at a colon as well cut
  it short at `b` and dropped the rest without a word.

### Standalone reference parsing

#### Changed

- `ReferenceParser.TryParseSheetA1` and `ReferenceParser.TryParseSheetName` return `false` for a
  sheet name `NameUtils.IsSheetNameValid` rejects, the rule the formula parsers now hold a sheet
  prefix to, instead of handing back a name no workbook could hold.

### Ast nodes and display strings

#### Fixed

- Write the specifier of a structured reference the way the parser reads it. A range of columns was
  joined with a comma rather than a colon, so `Table1[[#Data],[A]:[B]]` came out as
  `Table1[[#Data],[A],[B]]`; the parser fills a missing last column in with the first, so the
  ordinary `Table1[Column]` came out as `Table1[[Column],[Column]]`; and an external reference lost
  the bang after its book prefix, so `[4]!Table1[Column]` came out as `[4]Table1[Column]`. None of
  the three parse back as the node they came from, and the visualizer puts them in its diagram. A
  lone specifier keeps only its own brackets and everything else gets a pair around the list, so
  `Table1[#Totals]` and `Table1[[#Headers],[#Data]]` are both written as they are read.
  `StructureReferenceNode` and `ExternalStructureReferenceNode` write the specifier in one place
  now, `StructuredReferenceWriter`, instead of each building its own.

- Escape a tick, either square bracket and a hash in the column name of a structured reference, the
  four characters the grammar has an escape for. Written bare they read as something else: a column
  called `#` came out as `[#]`, and a hash after a bracket starts a keyword, so the string no longer
  parsed at all; a column called `[Col` came out as `[[Col]`. The library already unescapes all four
  when it reads a name, so the two halves now agree.

### Formula modification and conversion

#### Changed

- Refuse a `FormulaModifier` that renames a sheet to a name `NameUtils.IsSheetNameValid` rejects,
  with an `InvalidOperationException` from `FormulaConverter.ModifyA1` and `ModifyR1C1`. A renamed
  sheet is written back into the formula, and a name no workbook could hold has no spelling to write
  it in: it needs quotes, and a quoted name holding a `?` reads back as a DDE item rather than as a
  sheet prefix, so the modification produced text the library could not read. The modifier is the
  caller's own code, so this is a fault in the call rather than in the formula and is not a
  `ParsingException`. Only a rename is held to the rule: `null` still means the sheet is gone and
  the part becomes `#REF!`, a name the modifier leaves alone is never refused, and the prefix of a
  DDE reference is an application and a topic rather than a sheet and was already left alone.

#### Fixed

- Refuse a formula that is empty or nothing but whitespace with a `ParsingException`, the type all
  four `FormulaConverter` methods document, instead of an `ArgumentException` naming a parameter
  the caller never passed. The same text reached the parser as a `ParsingException` and the
  converter as an argument error, so which exception a caller saw depended on which entry point
  read it. A null formula is still an argument error, because that is a fault in the call rather
  than in the formula.

- Name `col` rather than `row` in the `ArgumentOutOfRangeException` for a column anchor outside the
  sheet.

### Sheet names and quoting

#### Changed

- `NameUtils.IsSheetNameValid` refuses a name that starts or ends with an apostrophe. Excel refuses
  one, and the library has its own reason to agree: a sheet prefix is quoted with apostrophes, so one
  at either end has nowhere to go. A leading apostrophe was worse than unreadable — `ShouldQuote`
  says such a name needs no quotes, so `'leading` was written bare as `'leading!`, which neither
  lexer reads at all. A trailing one was written `'trailing'''!`, which the Rolex lexer reads back
  correctly but the ANTLR lexer reads as a DDE item; that divergence is now unreachable through the
  library. An apostrophe anywhere else is ordinary and is doubled inside the quotes, so `Jane's` and
  `a'b` are names as before.

  The Pratt parser accepted `'''leading'!A1` and `'trailing'''!A1` and no longer does, which brings
  it into line with the main parser — that one already refused both, reading the quoted text as a
  DDE item. No formula in the enron or euses data sets reads differently.

- `NameUtils.ShouldQuote` says a name starting with an apostrophe has to be quoted. The quoting
  tables are collected from what Excel saves, and Excel refuses to name a sheet that way, so the
  probe had nothing to observe and the table recorded the fallback: the name needed no quotes and was
  written bare. `ShouldQuote` answers for the application and the topic of a DDE link as well, and
  either of those can start with an apostrophe, so the answer is not academic. The unobservable row
  is gone from `tools/sheet-quotation/ident-sheet-first.txt`, the way the seven characters Excel
  refuses anywhere are already left out of both tables; `ident-sheet-next.txt` keeps its `0027 YES`,
  which is a real observation.

### Packaging and tooling

#### Added

- A differential sweep of the two lexers, `AntlrCompatibilityTests.Produce_same_tokens_for_every_short_input`,
  over every string of up to four characters from a bracket-and-punctuation alphabet. The data set
  comparison only says the two agree on text somebody wrote, and text nobody wrote is where they
  drift apart: no formula in enron or euses holds `[ ]`. Nothing is skipped: the sweep holds the
  whole run to a recorded list of the 20 inputs the two lexers read differently, each with the token
  stream both of them produce, so a new divergence and a change to a known one both fail. All 20 are
  the same defect, a bracket holding nothing but spaces, read alone and after and before other
  tokens. It is a defect in Rolex's DFA construction, not a stale table: the regular expression in
  `LexerA1.rl` refuses `[ ]`, the committed table is what the vendored build produces from it, and
  rewriting the column name as `X (Y* X)?` rather than `(X Y*)? X` changes the table without
  changing this.

- A coverage-guided fuzzing harness, `src/ClosedXML.Parser.Fuzz`, driven by libFuzzer through
  SharpFuzz and run from `fuzz.ps1`. Five targets cover formula parsing in both reference styles,
  formula modification, conversion between styles and the standalone reference parsers. Each checks
  a property a wrong answer breaks rather than only that the library did not crash: a reference
  written back out has to parse as the node it came from, a modification that changes nothing has
  to return the formula character for character, and text the library wrote has to be text the
  library can read. The seed corpus is committed alongside, and every defect found keeps its input
  there. See `src/ClosedXML.Parser.Fuzz/README.md`.

## v3.0.0 - 2026-09-13

### Summary

XLibur.ClosedXML.Parser 3.0.0 is the first release of this fork of ClosedXML.Parser 2.0.0,
published under a new package id with the `ClosedXML.Parser` namespace unchanged. The largest
change is that a formula modification now copies every part of the formula it does not change,
character for character, instead of writing each reference back from the values the parser read: a
modifier that changed nothing used to drop quotes a sheet name was written with, collapse an area of
one cell and re-quote unrelated references across the whole formula. Breaking changes come with it.
`IAstFactory` gains three methods, `SheetErrorNode` for a sheet-qualified `#REF!` and two for
dynamic data exchange references, and `RefModVisitor` becomes `FormulaModifier`, carrying only the
five methods a modification overrides. The parser also reads more of what Excel writes: dynamic data
exchange references, bang names such as `!SomeName`, the ten error values Excel added after
[MS-XLSX] was written, `@` wherever a reference can start, and a space intersection after braces.
The library now quotes a sheet name the way the file format requires rather than the way the formula
bar displays it, which covers 41 codepoints in the first position and 37 in a later one that the old
tables left bare. R1C1 gains the two entry points it lacked, `FormulaConverter.ModifyR1C1` and
`ReferenceParser.TryParseR1C1`.

### Lexer and grammars

#### Added

- Parse dynamic data exchange (DDE) references. Excel stores one as the book prefix of
  its link followed by the quoted item, `[1]!'id1?req?AAPL'`, and displays it with the
  application and the topic of the link instead, `Sdemo123|tik!'id1?req?AAPL'`. Both
  forms now parse. A quoted item was a lexer error, so every such formula failed,
  including 3,276 formulas in the Enron and EUSES data sets that the tests had filed as
  invalid external references. [MS-XLSX] has no production for DDE, so the item is a new
  token, `DDE_ITEM`. It is the last token of `FormulaLexer.g4`, so no other token ID
  moves, and the ANTLR lexer and both Rolex DFA tables are regenerated. Before the token
  was added, the tables were regenerated from the unchanged grammar and matched the
  committed ones byte for byte, so they differ only by the new token. A sheet name can
  contain `|`, so a prefix is read as a DDE link only when a quoted item follows it:
  `a|b!A1` is still a reference into the sheet `a|b`. This is what the skipped ClosedXML
  test `Reference_can_be_dynamic_data_exchange` needs. Two displayed forms are still not
  recognised. A bare item (`MT4|BID!EURUSD`) cannot be told from a name in a sheet called
  `MT4|BID` and still parses as one. A quoted topic (`App|'topic'!'item'`) still does not
  parse.

#### Fixed

- Parse a bang name, e.g. `!SomeName`. The lexer had no token for a name after a bang, so
  `!SomeName` and `SUM(!SomeName)` failed in both reference styles with `Unable to
  determine token`, although `IAstFactory.BangName`, `BangNameNode` and
  `CopyVisitor.BangName` were already in place. [MS-XLSX] 2.2.2.1 forbids a bang name in a
  cell formula, but the formula of a defined name uses it. The name is a new token,
  `BANG_NAME`, declared last in `FormulaLexer.g4` so no other token ID moves, and the ANTLR
  lexer and parser, both Rolex grammars and both DFA tables are regenerated. A reference
  such as `A1` is also a valid name, so the two tokens tie on `!A1`, and the bang reference
  is declared first and wins: `!A1`, `!$A$1`, `!A1:B2` and, in R1C1, `!RC` are still bang
  references. A name can't be `TRUE` or `FALSE`, so `!TRUE` and `!FALSE` are refused. A bang
  before a structure reference (`!Sales[Amount]`) is still refused, because [MS-XLSX]
  defines a bang name as a plain name.
  [#14](https://github.com/XLibur/ClosedXML.Parser/issues/14)

- Lex the error values Excel added after [MS-XLSX] was written: `#SPILL!`, `#CALC!`,
  `#FIELD!`, `#BLOCKED!`, `#CONNECT!`, `#BUSY!`, `#UNKNOWN!`, `#EXTERNAL!`, `#PYTHON!` and
  `#TIMEOUT!`. The lexer knew only the [MS-XLSX] list, which ends at `#GETTING_DATA`, so a
  formula such as `ERROR.TYPE(#SPILL!)` failed in both reference styles with `Unexpected
  token SPILL`. That names the token of a bare `#`, the spill operator, not the error. They
  are error constants like the others, so `IAstFactory.ErrorValue` receives them in upper
  case and no parser rule changes. The list is Microsoft's `ErrorCellValueType` plus
  `#UNKNOWN!` from Python in Excel. The internal Pratt lexer accepts them too.
  [#12](https://github.com/XLibur/ClosedXML.Parser/issues/12)

- Treat malformed UTF-16 as invalid input instead of throwing out of the lexer. A trailing
  high surrogate read past the end of the input: the bounds check was `index >=
  input.Length`, which can never be true, because the caller only calls into the reader
  while `index < input.Length` — it should have been `index + 1`. Text ending in a lone
  high surrogate therefore threw `IndexOutOfRangeException`, and a high surrogate followed
  by anything other than a low surrogate threw `ArgumentOutOfRangeException` from
  `char.ConvertToUtf32`. A surrogate is now only combined when a low surrogate actually
  follows it; anything else is lexed as an error token, so `TryParseA1` and `TryParseR1C1`
  return `false` rather than throwing. Paired surrogates are unaffected.

- Reject a written R1C1 axis number of zero. `C0` parsed as if it were `C`, so
  `TryParseR1C1("C0")` returned `true` and `ToA1("C0")` quietly produced `C:C`. Rows and
  columns are numbered from 1; only a missing number (`R`, `C`) and a bracketed zero
  (`R[0]`, `C[0]`) mean an axis relative to the current cell. The axis reader could not
  tell an absent number from a written `0`, because both left its accumulator at zero.
  Only columns were affected — the grammar had a bare zero for a column but not for a row,
  so `R0` and `R0C0` were already refused. The bare zero is now gone from the grammar and
  the R1C1 DFA is regenerated, so `C0`, `R1C0` and `C0:C2` lex as a name rather than as a
  reference and are refused before the reader sees them. `ToA1("C0")` now round trips it as
  a defined name, which is what it is.

### Formula parsers

#### Fixed

- Parse a space intersection after an expression in braces, e.g. `(A1) B2`. The lexer puts the
  whitespace around an operator into its token, so the `)` of `(A1) B2` is lexed as `) ` and there is
  no `SPACE` token left for the intersection operator. Both parsers looped on a `SPACE` token, so
  `(A1) B2` failed with "the rest `B2` wasn't" parsed and `SUM((A1) B2)` with an unexpected token,
  although the comment that explains the backtracking to a reference expression in `FormulaParser`
  uses this very shape as its example. A space at the end of the token before a reference is now the
  intersection operator too, which also fixes the other tokens that take the space: a spill range
  (`A1# B2`), a structured reference (`[Col] B2`) and a call of a function that returns a reference
  (`INDEX(A1:B2,1,1) B2`). It is the operator only before a reference, so `(A1) + B2` is still an
  addition. `FormulaParser.g4` gets the same alternative behind a predicate, the way the space before
  an `@` already is, and the ANTLR parser is regenerated; the lexer grammar and both DFA tables are
  untouched. A space before an `@` that another token took, `(A1) @B1`, is still not the intersection
  operator. No formula of the data sets parses differently.

- Keep the range of an expression in braces that turns out to be a reference, e.g. `(A1):B2`. The
  parser reads `(A1)` as a value expression, and when the `:` shows it is a reference expression, it
  backtracks and passes the node it has already read to the reference expression. That expression
  took its start from the token the parser had reached, which is past the braces, so every range
  around them began too late. A modification then spliced the text at the wrong place:
  `SUM((Total_Cost Jan):(Total_Cost Apr.))` of the EUSES data set came back as
  `SUM(Total_Cost Jan)(Total_Cost Jan):(Total_Cost Apr.))`, and its R1C1 form no longer parsed. The
  node the parser has already read now carries the index it starts at.

- Parse `LOG10(` in an A1 formula as the function `LOG10`. `LOG10` is also a cell, column `LOG`
  row 10, so the lexer reads `LOG10(` as a cell function, and `IAstFactory.CellFunction`
  received it. `RefModVisitor` special-cased the name by scanning the formula text, but every
  other factory, e.g. an evaluator, had to know it too. A cell function is a construct of a
  macro sheet and no other function has a name that is also a cell, so the parser now calls
  `IAstFactory.Function` for it. A cell function on any other cell, e.g. `B$3(5)`, is
  unchanged, and so is R1C1, where `LOG10` isn't a cell.

- Parse the implicit intersection operator `@` wherever a reference operand can start.
  It parsed only at the head of a whole reference expression. `SUM(@A1:A4)`,
  `IF(@A1,1,2)` and `D3:@A1:C2` failed with `Unexpected token INTERSECT`, and
  `A1:B2 @C1:C9` stopped after `A1:B2`. R1C1 had the same failures, e.g.
  `SUM(@RC:R[3]C)`. An argument entered the reference rules one level below the only rule
  that accepts `@`. The ANTLR grammar already went through that rule, so only the
  recursive descent parser refused `@` in an argument. The precedence of `@` does not
  change. It binds looser than `:` and the space, so an operand that starts with `@` takes
  the rest of the intersection: `D3:@A1:C2` is `D3:(@(A1:C2))`, and `SUM(@A1:A4)` takes the
  implicit intersection of the whole range. Excel displays a legacy formula the same way,
  e.g. `ABS(@A1:A10)`. The lexer puts the space before `@` into the `INTERSECT` token, so
  after a reference, a space before `@` is the intersection operator. Without the space,
  `A1@B1` is still refused. A closing brace and the spill operator `#` take the space
  after them into their own token, so `(A1) @B1` and `A1# @B1` are refused too. The
  recursive descent parser also read an `@` after a reference in braces as the prefix of
  that reference, so it accepted `(A1) @:B1` as `@((A1):B1)`. The ANTLR parser refused it,
  and now both parsers do. The ANTLR grammar has the same rules and its parser is
  regenerated. The test helper `AssertFormula.CstParsed` also fails now when the ANTLR
  parser recovers from an error in a nested rule. Before this change, it accepted
  `D3:@A1:C2`, which the ANTLR parser did not parse.
  [#13](https://github.com/XLibur/ClosedXML.Parser/issues/13)

- Read the called cell of a cell function in the formula's reference style.
  `TokenParser.ExtractCellFunction` always read it as A1, so in R1C1 mode `R7C3(TRUE)` was
  read as the A1 cell `R7` and the `C3` was thrown away. It failed silently, because what
  it produced still looked like a plausible reference. `FormulaConverterToA1Tests` carried
  the case as `Skip = "Parser bug"`, and its expectation was wrong as well — `R7C3` is
  absolute row 7 and absolute column 3, so it converts to `$C$7`, not `$E$11`. The
  reference style is now an adapter taken once beside the DFA table it belongs with, so
  the table and the reader cannot disagree and there is no longer a style flag that can be
  passed incorrectly.

- Parse a quoted sheet prefix in the Pratt parser. `QIdent` was lexed but no prefix
  parselet was registered for it, so every quoted sheet reference failed — `'New York'!A1`
  and `'Jane''s'!A1` as much as anything else a serializer quotes. The new parselet strips
  the apostrophes, collapses the doubled ones, and handles `'sheet'!A1`, `'sheet'!name` and
  `'first:last'!A1`. External workbook prefixes stay unsupported, as they are on the
  unquoted path.

- Parse a keyword list that is a whole inner reference.

### Standalone reference parsing

#### Added

- `ReferenceParser.TryParseR1C1`. Every public method of `ReferenceParser` lexed with the
  A1 table, so a caller holding an R1C1 reference had no entry point at all, and the
  library's own tests had to reach through `InternalsVisibleTo` to parse one. The
  reference is read as written: a relative axis keeps its offset and is not resolved
  against an anchor cell, so `R[-1]C` gives a relative row of -1 and a relative column of
  0. The other five public methods keep their A1-only form.

#### Fixed

- Read an area whose colon has spaces around it, e.g. `A1 : B2`, in `ReferenceParser`. The
  lexer puts the whitespace around `:` into the colon token, but `ReferenceParser` read the
  whole text as if the colon were bare, so `TryParseA1("A1 : B2")` returned `true` with the
  area `A1::-16`, and `TryParseR1C1("R1C1 : R2C2")` threw `InvalidOperationException`. It now
  reads each cell of such an area, as the formula parser already did.

### Ast factory

#### Changed

- Give a sheet-qualified `#REF!` its own method on `IAstFactory`, `SheetErrorNode`. A ref error such
  as `Sheet1!#REF!` or `'[1]Jane''s'!#REF!` used to arrive at `ErrorNode`, whose `range` covered the
  sheet prefix while its `error` did not, so a factory that wanted the sheet had to compare the two
  lengths, slice the formula text and lex the prefix again. `FormulaModifier` did exactly that, and
  no other factory could: the Ast, the visualizer and every implementer outside this repository saw
  `Sheet1!#REF!` as a bare `#REF!` and lost the sheet. The parser has read the sheet and the book
  index already, so it now hands them over, `AstFactory` keeps them in a `SheetErrorNode` record, and
  a modification renames that sheet like the sheet of any other reference. `ErrorNode` keeps the
  errors with no sheet to rename: `#REF!`, `#REF!A1`, `#REF!#REF!` and `!#REF!`. The grammar allows
  one sheet here, optionally behind a book prefix, and never a sheet range, so the method takes one
  sheet name and a nullable workbook index. The written output doesn't change.
  - BREAKING CHANGE: every implementer of `IAstFactory` has to add `SheetErrorNode`. netstandard2.0
    has no default interface methods, so it can't be given a default.

- `IAstFactory` has two new methods: `ExternalDynamicDataExchange` for the stored form of
  a DDE reference and `DynamicDataExchange` for the displayed form. This breaks every
  implementation, because the library targets netstandard2.0, which has no default
  interface methods. `CopyVisitor` and `RefModVisitor` write a DDE reference back in the
  form it was written in, normalised the way a sheet reference is (e.g. a space after the
  `!` is dropped). The `application|topic` prefix of the displayed form is not a sheet, so a sheet
  rename leaves it alone. It stays bare, the way Excel writes it, although a sheet of the
  same name would be quoted because of the `|`; it is quoted only when it would not read
  back as the same link, e.g. with a space.

### Ast nodes and display strings

#### Fixed

- Quote a first sheet that is also a cell in the display string of a 3D reference, e.g.
  `'PWD1:Dec'!A1`. A written formula has quoted it since the fix for
  [#31](https://github.com/XLibur/ClosedXML.Parser/issues/31), but `Reference3DNode` wrote it bare,
  and a bare `PWD1:Dec!A1` reads back as a range of the cell `PWD1` and the reference `Dec!A1` — a
  different node, silently, without an error to show for it. The two writers each held a copy of the
  rule, so fixing one left the other behind. The condition lives in `NameUtils` now and both ask it.
  Nothing else changes: a cell-like last sheet was never in doubt, so `Jan:PWD1!A1` stays bare, and
  a book prefix already says a sheet prefix has started, so `[2]PWD1:Dec!A1` does too.
  [#40](https://github.com/XLibur/ClosedXML.Parser/issues/40)

- Quote a sheet name that needs quotes in the display string of an Ast node. `SheetNameNode` and
  `SheetErrorNode` were the only nodes that did, so a sheet called `My Sheet` came out bare from the
  other seven: `My Sheet!A1` from `SheetReferenceNode`, `[1]My Sheet!A1` from
  `ExternalSheetReferenceNode`, and the same from `ExternalSheetNameNode`, `ExternalFunctionNode`,
  `FunctionNode`, `Reference3DNode` and `ExternalReference3DNode`. None of those strings parse back
  as the node they came from, and the visualizer puts them in its diagram. The rule is the one the
  library already applies to a written formula: quote when `NameUtils.ShouldQuote` says so, double
  an apostrophe inside the name, and let the quote wrap the whole prefix, book index included,
  `'[2]Jane''s'!A1`. Either sheet of a 3D reference needing quotes quotes the pair,
  `'My Jan:Dec'!A1`. A name that needs no quotes still stays bare. All nine nodes that carry a sheet
  write their prefix in one place now, `SheetPrefixWriter`, instead of each building its own.
  [#34](https://github.com/XLibur/ClosedXML.Parser/issues/34)

### Formula modification and conversion

#### Added

- `FormulaConverter.ModifyR1C1`, the R1C1 counterpart of `ModifyA1`. `ModContext.IsA1` tells a
  modifier the reference style of the formula, and a reference it gets is in that style.

#### Changed

- A formula modification now writes a part of the formula again only when it changes that part, and
  copies the rest of the text character for character. It used to write every reference, sheet
  prefix and area again from the values the parser read, so a modifier that changes nothing still
  changed the text: quotes a sheet name doesn't need were dropped (`'Wk2'!C5` gave `Wk2!C5`), quotes
  it would be written with were added (`592101500!D11` gave `'592101500'!D11`), an area of one cell
  was collapsed (`'Org Chart'!D5:D5` gave `'Org Chart'!D5`), a structured reference lost the braces
  of a single keyword (`[[#All]]` gave `[#All]`), and the whitespace before a formula was dropped.
  Renaming one sheet therefore re-quoted unrelated references across the whole formula. Of the
  2,231 formulas in the Enron and EUSES data sets that a do-nothing modifier used to change, 18 are
  left, and all 18 are the deliberate exception below. A part is compared as a whole, so a reference
  whose sheet is renamed is still written again in full and its area comes out as the parser read
  it. The exception: a ref error that swallowed a reference, `#REF!A1` or `#REF!#REF!`, is still
  always written as `#REF!`, because Excel can't parse the longer form and saves such a reference as
  a plain `#REF!`.
  - A conversion between reference styles writes every reference again by definition, so its output
    is unchanged apart from the whitespace before a formula, which it now keeps: 184 of the 238,572
    data set formulas.
  - `CopyVisitor` is gone. It was internal, and writing the text is now the one job of the rewriter
    behind `FormulaConverter.ModifyA1` and `ModifyR1C1`.

- Replace `RefModVisitor` with `FormulaModifier`, which has only the methods a modification
  overrides: `ModifySheet`, `ModifyTable`, `ModifyFunction`, `ModifyRef` and
  `ModifyCellFunction`. A method that returns `null` still replaces the part with `#REF!`.
  `RefModVisitor` implemented the 34 methods of `IAstFactory`, 22 of them only to pass the
  call on, and the formula text was rebuilt from offsets by it, by `CopyVisitor` and by
  `ModContext`, all of them public. Now that is inside the library. The breaking changes:
  - `RefModVisitor` is renamed `FormulaModifier` and doesn't implement `IAstFactory`.
    `FormulaConverter.ModifyA1` takes a `FormulaModifier`. To migrate, derive from
    `FormulaModifier`; an override of `ModifySheet`, `ModifyTable` or `ModifyFunction`
    doesn't change.
  - `ModifyRef` and `ModifyCellFunction` are protected, so they can be overridden outside the
    library, e.g. to shift references when rows are inserted. They were internal, although
    the class invited overriding them.
  - `CopyVisitor` and `TransformedSymbol` are internal. `RefModVisitor` used a `CopyVisitor` of
    its own, so an override of `CopyVisitor` never changed a modification.
  - A `ModContext` can't be created outside the library, and it doesn't expose the text of the
    formula any more, so a modifier can't cut the formula by offsets. `Sheet`, `Row`, `Col`
    and `IsA1` stay.
  - The obsolete `FormulaConverter.ModifyA1` overload without a sheet and the obsolete
    `ModContext` constructor are removed.

#### Fixed

- Leave the sheets of a 3D reference into another workbook alone when a sheet is renamed or
  deleted. `RefModVisitor.ExternalReference3D` passed both sheets of `[1]First:Last!A1` to
  `ModifySheet`, so renaming a sheet of this workbook renamed the sheet of the same name in
  the other workbook, and deleting it turned the reference into `#REF!`. Every other reference
  behind a book prefix, e.g. `[1]Sheet!A1`, `[1]Sheet!Name` or `[1]Sheet!F(1)`, already left
  its sheet alone, and now the 3D reference does too.

- Keep the sheet of a sheet-qualified `#REF!` when a formula is converted or modified.
  `RefModVisitor.ErrorNode` cut the sheet out of the formula text instead of reading the
  sheet prefix, so a quoted sheet was quoted again: `FormulaConverter.ToR1C1("'Old sheet'!#REF!", 1, 1)`
  gave `'''Old sheet'''!#REF!`, which doesn't parse back, and a rename of `Old sheet` missed
  it. A space after the `!` became part of the name (`Old! #REF!` gave `'Old!'!#REF!`), a
  bang reference `!#REF!` threw `ArgumentException`, and the book index of
  `'[1]Old sheet'!#REF!` reached `ModifySheet` as part of the sheet name. The sheet is now
  read the way the parser reads it, and a space after the `!` is dropped as it is for a
  sheet reference. A sheet behind a book prefix belongs to another workbook and is left as
  it is. 116 formulas of the Enron and EUSES data sets that didn't survive a conversion to
  R1C1 and back now do.

- Write formula numbers with the invariant culture. `ToR1C1` used the current culture's
  negative sign, so under sv-SE, fi-FI or nb-NO (negative sign U+2212) it emitted
  `RC[−1]`, which the R1C1 reader could not parse back. Upstream issue
  [ClosedXML/ClosedXML.Parser#30](https://github.com/ClosedXML/ClosedXML.Parser/issues/30).

### Sheet names and quoting

#### Added

- `NameUtils.ShouldQuoteAsFirstSheet`, which answers whether a name needs quotes in the first
  position of a 3D reference. `ShouldQuote` answers for a name standing on its own and
  deliberately leaves a name shaped like a reference bare, because the `!` of `PWD1!A1` settles
  it. The first sheet of a bare `first:last!` has no `!` in front of it yet, so a cell-like name
  lexes as the cell and takes the prefix with it. The two callers that write a sheet prefix, one
  for a formula and one for the display string of an Ast node, ask this instead of keeping the
  rule themselves. A caller writing a 3D prefix of its own needs the same answer and had no way
  to get it.

#### Fixed

- Quote a 3D reference whose first sheet is also a cell, e.g. `'PWD1:Last'!A1`. The bare form was
  written whenever neither sheet name needed quotes, but a bare `first:last!` is read as a name, a
  colon and a single sheet prefix, and `PWD1` (column `PWD`, row 1) lexes as a cell, not a name. So
  `PWD1:Last!A1` didn't parse back: the library couldn't read what it had just written.
  `NameUtils.ShouldQuote` answers for a name standing on its own, where the `!` of `PWD1!A1` settles
  it, and in the first position of a 3D prefix there is no `!` yet. The first sheet is now quoted
  unless the lexer reads it as a name. Nothing else changes: a book prefix already tells the lexer a
  sheet prefix has started, so `[3]PWD1:Last!A1` stays bare, and a cell-like last sheet was never in
  doubt, so `First:PWD1!A1` does too. A prefix is written without knowing the reference style of the
  formula it goes into, so the name has to be a name in both styles: a sheet called `R1C1` or `C` is
  now quoted as the first sheet of a 3D reference in an A1 formula as well, where it would have read
  back. Written output changes for these names, but no formula of the Enron, EUSES or contributions
  data sets has such a sheet, so their recorded outputs are unchanged. The check costs a lex of the
  first sheet name in each style, and only for a 3D prefix that would otherwise be written bare.

- Quote sheet names the way Excel's file format requires, not the way its formula bar
  displays them. The quotation tables were collected from the formula bar, which is more
  permissive than the file format: Excel shows `ABC～!A1` for a sheet named `ABC～`
  (U+FF5E) but stores `'ABC～'!A1`. For 41 codepoints in the first position and 37 in a
  later one the tables said no quotes were needed when Excel quotes. For some of those
  Excel refuses to open a workbook that references them unquoted, and which ones depends
  on the position: U+2028, U+2029, U+202A–U+202E, U+303D and U+303E as the first
  character, U+2065–U+2069 and U+303D anywhere. The tables were re-collected from saved
  workbooks across the whole BMP; see `tools/sheet-quotation`. Upstream issue
  [ClosedXML/ClosedXML.Parser#29](https://github.com/ClosedXML/ClosedXML.Parser/issues/29).

- Quote a sheet named `TRUE` or `FALSE`, in any casing. Every character is unremarkable
  on its own, so only the whole name gives it away; unquoted, Excel reads `TRUE!A1` as a
  logical literal and refuses to open the file.

- Escape apostrophes in a sheet name relative to where the name was appended.
  `NameUtils.EscapeName` replaced from a hardcoded index 1, which is only correct when
  the `StringBuilder` is empty. Every caller happens to pass an empty builder, so no
  output was wrong, but the helper mangled the formula for any that did not.

### Packaging and tooling

#### Changed

- Forked from ClosedXML.Parser 2.0.0 and published as `XLibur.ClosedXML.Parser`. The
  `ClosedXML.Parser` namespace is unchanged.

- The Rolex grammars `LexerA1.rl` and `LexerR1C1.rl` are generated from `FormulaLexer.g4`
  by a new converter, `tools/Antlr2Rolex`. It replaces the Antlr2Rolex tool the README
  named, which was never published, so the grammars had been edited by hand. A test
  regenerates both and fails when a committed one differs, so the ANTLR grammar and the
  Rolex lexer can no longer drift apart unnoticed. The first run found such a drift: the
  fix that made `C0` a name had edited `LexerR1C1.rl` but not the R1C1 section of
  `FormulaLexer.g4`, which now has it too. The generated grammars differ from the
  committed ones only in brackets (the hand-written `DDE_ITEM` and the absolute column),
  and both DFA tables regenerated from them match the committed tables byte for byte, so
  the lexer is unchanged. The Rolex build that generates the tables is now vendored in
  `tools/rolex/91a2d6d`, and a Windows CI job regenerates both tables with it and fails
  when a committed table differs, so a grammar can't be committed without its table.
