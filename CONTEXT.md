# ClosedXML.Parser

A lexer and parser for Excel formulas. It turns formula text into an abstract syntax
tree so the formula can be evaluated.

## Language

### Notation

**Reference style**:
The notation a formula's references are written in, either A1 or R1C1. A formula is
parsed in one style and every reference in it is read in that style.
_Avoid_: mode, notation, dialect

**A1**:
The reference style that names a cell by column letter and row number (`C7`), with `$`
marking an axis absolute (`$C$7`).
_Avoid_: alphanumeric style

**R1C1**:
The reference style that names a cell by row and column number, absolute when written
bare (`R7C3`) and relative to the formula's own cell when bracketed (`R[7]C[3]`).
_Avoid_: numeric style, offset style

### Formula text

**Stored formula**:
The formula as it is written in the file. This is what the parser reads.
_Avoid_: raw formula, file formula

**Displayed formula**:
The formula as Excel shows it in the formula bar. It differs from the stored formula —
`IFS` is stored as `_xlfn.IFS`, `@` is stored as `[#This Row]` — and is out of scope.
_Avoid_: user formula, UI formula

**Future function**:
A function newer than the file format, stored with an `_xlfn.` prefix.

### References

**Sheet prefix**:
The part of a reference naming the sheet it points into, up to and including the `!`.
Quoted (`'New York'!`) when the sheet name requires it, bare (`Sheet1!`) when it does
not.
_Avoid_: sheet qualifier

**3D reference**:
A reference spanning a range of sheets, written with a first and last sheet name
(`first:last!A1`).
_Avoid_: sheet range reference

**Sheet range**:
The two sheets a 3D reference names, its first and its last (the `first:last` of
`first:last!A1`). The reference covers both of them and every sheet standing between them in
the workbook; which sheets those are is tab order, and the parser reads a formula rather than
a workbook, so it holds the two names and nothing else.
_Avoid_: sheet span, 3D range

**Bang reference**:
A reference with an empty sheet prefix (`!A1`), pointing into the workbook scope rather
than a named sheet.

**Structured reference**:
A reference addressing a table by name and its parts by column or region rather than by
cell (`Table1[Column]`).
_Avoid_: table reference, intra-table reference

**Sheet error**:
A reference whose area is gone but whose sheet is not, written `Sheet1!#REF!`. The sheet is still
named, so a formula modification renames it like the sheet of any other reference. A reference whose
sheet itself was deleted is a plain `#REF!` instead.
_Avoid_: ref error (for this one), deleted reference

**Cell function**:
A call that uses a cell reference as the function being called (`R7C3(TRUE)`), rather
than a function name. A macro-sheet construct, and written in the formula's reference
style like any other reference.

**Dynamic data exchange reference**:
A reference to an item that another application serves over dynamic data exchange (DDE).
Stored after the book prefix of its DDE link (`[1]!'id1?req?AAPL'`) and displayed after the
link's application and topic (`Sdemo123|tik!'id1?req?AAPL'`). The parser recognises one only
when the item is quoted: a bare item (`MT4|BID!EURUSD`) reads as a name in a sheet called
`MT4|BID`.
_Avoid_: DDE formula, DDE name

**DDE link**:
The application and the topic a dynamic data exchange reference reads from, written
`application|topic`. Stored as a `ddeLink` in an external link part.
_Avoid_: DDE server (for the pair), DDE topic (for the pair)

### Changing formulas

**Formula modification**:
Rewriting a stored formula so its sheets, tables, functions and references follow a change
to the workbook, such as a renamed or deleted sheet, while the rest of its text stays as
written. A sheet behind a book prefix belongs to another workbook and is never renamed.
_Avoid_: transformation, rewrite

A part of a formula is written again only when a modification changes it, i.e. when the answer it
gives differs from what it was asked about. Every other part keeps its own text, character for
character: the quotes a sheet name was written with, an area of one cell written `D5:D5`, the
braces of a structured reference, and the whitespace around and inside the formula. A part is
compared as a whole, so a reference whose sheet is renamed is written again in full, and its area
then comes out as the parser read it, not as it was written.

A sheet range is asked about as a whole rather than one sheet at a time, because deleting the sheet
at either end narrows the reference instead of breaking it: `Sheet1:Sheet3!A1` becomes
`Sheet2:Sheet3!A1` when `Sheet1` is deleted. Naming the sheet that takes over needs tab order, so
the answer comes from the caller, and a modification that doesn't give one asks about each end on
its own and writes `#REF!` when either sheet is gone.

**Swallowed ref error**:
A ref error that ate the reference after it, `#REF!A1` or `#REF!#REF!`. Excel can't parse that form
and saves a reference whose sheet was deleted as a plain `#REF!`, so a formula modification writes
it as `#REF!` even though nothing changed it. It is the one exception to the rule above.
_Avoid_: deleted reference

## Adding to IAstFactory

The library targets `net8.0`, `net10.0` and `net11.0`, which all have default interface methods, so **a new member of
`IAstFactory` ships with a default implementation and is not a breaking change**. The default
has to answer the way the library answered before the member existed, so an implementer that
never hears of it keeps getting what it always got.

This was not true while the library targeted `netstandard2.0`, which has no default interface
methods. `SheetErrorNode`, `ExternalDynamicDataExchange` and `DynamicDataExchange` each went out
as a breaking change to every implementer for that reason alone. The existing members are left as
they are: giving one a default now would say the library has an answer of its own for a node only
the caller can build.
