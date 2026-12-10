# QDiff

QDiff is a small side-by-side graphical comparer for text and binary files. It
uses Python's standard library and Tkinter, with no third-party packages.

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

## Controls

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
