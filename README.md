# QDiff

QDiff is a small side-by-side graphical comparer for text and binary files. It
is available as a Python/Tkinter application and as a C#/Avalonia application.
The Python version uses only the standard library and has no third-party
packages.

The window shows the selected files in synchronized panes. Changed lines are
highlighted, and the Previous/Next controls jump between change blocks. Binary
files are shown as hex dumps with byte offsets and printable ASCII alongside
the hexadecimal bytes.

## Screenshots

### Text comparison

![QDiff comparing text files](qdiff_text.png)

### Hex comparison

![QDiff comparing binary files in hex view](qdiff_hex.png)

## Requirements

- Python 3.6 or newer
- Tkinter (often packaged separately from Python on Linux)

## Run

Launch the file chooser:

```sh
python3 qdiff.py
```

Or provide the two files on the command line:

```sh
python3 qdiff.py path/to/left.txt path/to/right.txt
```

## C# version

The C# desktop application is in [`csharp/`](csharp/). It uses Avalonia and
requires the .NET 10 SDK. From the repository root, launch the file chooser with:

```sh
./csharp/test.sh
```

Or compare two files directly:

```sh
./csharp/test.sh path/to/left.txt path/to/right.txt
```

The script builds and runs the application. The .NET SDK restores the Avalonia
dependencies when needed.

To publish a self-contained, single-file Windows x64 executable from Linux or
Windows, run:

```sh
./csharp/publish.sh
```

The published files are written to
`csharp/bin/Release/net10.0/win-x64/publish/`; the application executable is
`qdiff.exe`. The .NET runtime is bundled, so users do not need to install .NET
separately. The executable targets Windows x64 and does not run on Linux.

## Controls

Both versions provide file selection, comparison, change navigation, font
size controls, and synchronized vertical scrolling. In the C# version, F7 moves
to the next change, Shift+F7 moves to the previous change, Ctrl+O opens a file
in the left pane, and Ctrl+Enter compares the files.

### Python controls

- **Left file… / Right file…**: choose or replace a file
- **Compare**: compare the currently displayed files
- **Previous / Next**: navigate change blocks (Shift+F7 / F7)
- **A− / A+**: decrease or increase the source-pane font size
- **Ctrl+O**: choose a file for the focused pane
- **Ctrl+Enter**: compare the selected files
- Scroll either pane vertically to scroll both panes together

QDiff identifies a file as binary when its contents contain NUL bytes or are
not valid UTF-8. Other files are displayed as UTF-8 text. Files are read into
memory when opened.

## License

QDiff is licensed under the GNU General Public License, version 3 or (at your
option) any later version. See [LICENSE](LICENSE) for the full license text.
