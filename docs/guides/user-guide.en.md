# KOTU — User Guide

> **As of v0.443.4.** KOTU is under active development. This guide describes the behaviour of the
> version above; later releases may add or change things without this page being reissued.

KOTU opens photos, videos, music, documents, archives and hardware information in a single window.
Double-click a file and the matching module takes over the centre of the window and the bottom bar.
Everything below is written as "what you can do and how", not "why it works that way".

The interface, editor and app-generated plain-text previews use the Windows default font for the
app language. The editor has no font-family selector. Editor text and Markdown code no longer use
a fixed-width font, so character alignment and wrapping can differ. Icons and formatting supplied
by a document, such as a PDF or HWP file, keep their own appearance.

---

## Contents

1. [The window](#1-the-window)
2. [Modules](#2-modules)
3. [Keyboard shortcuts](#3-keyboard-shortcuts)
4. [Side panels](#4-side-panels)
5. [The built-in file browser](#5-the-built-in-file-browser)
6. [File associations and the Start menu](#6-file-associations-and-the-start-menu)
7. [Several windows at once](#7-several-windows-at-once)
8. [Settings](#8-settings)
9. [The three icons](#9-the-three-icons)

---

## 1. The window

Every KOTU window has the same three parts.

- **Centre** — the module view: the photo, the video, the PDF, the archive listing.
- **Bottom bar** — one row, 44 px tall. On the left the **menu** button and the **Open file** button;
  at the right end the **screen mode** button; the rest belongs to whichever module is open.
- **Two side panels** — a **left** panel (folder tree and file list) and a **right** panel
  (information about the current file). Opening a module starts with **both** of them open;
  opening a file directly hides both until you call them.

The side panels are opaque **sidebars**: an open panel stands beside the content and makes the
centre narrower. Either panel is 25% of the window width.

### 1.1 Screen modes

The window switches between **windowed** and **full screen**. Side panels keep their arrangement
independently; use `F11` and `F12` to show or hide them in either state.

- `Enter` toggles full screen when the focused control does not need Enter for typing, opening a
  selected file, or another action of its own.
- `Alt`+`Enter` toggles full screen while typing in the document editor, including documents opened
  through All Readable. It preserves text, selection and Undo; plain `Enter` remains a line break.
  Hold the chord and it toggles only once. Adding `Ctrl`, `Shift` or the Windows key leaves the
  chord to the focused control. IME composition, dialogs, renaming and Jobs keep their own input.
- `Esc` and the mouse back button leave full screen before continuing with the next thing they can
  undo (see [3.6](#36-going-back)). The Open file browser takes priority when it is open.
- The **screen mode** button at the right end of the bottom bar uses the same toggle. Its tooltip
  says *Full screen* or *Exit full screen*.

The same two states apply before a file is open. While the **Open file** overlay is up, its browsing
controls own the keyboard and screen mode does not change.

**In full screen the bottom bar gets out of the way.** After three seconds without mouse or touch
input it slides out of sight, whatever you are looking at; move the pointer, tap, or bring the
pointer near the bottom edge and it comes back. The same auto-hide runs in a window while a video
is playing — see [2.2](#22-video). The mouse pointer itself is never hidden.

Switching module keeps the current fullscreen state.

**Opening a file** does not change the fullscreen state. Opening the **Open file** browser
suspends fullscreen shortcuts until you leave it — see [5](#5-the-built-in-file-browser).

### 1.2 The title bar

The title bar shows `1-KOTU`, or `1-KOTU - filename` once a file is open. The number in front is the
window number: the first window is `1-KOTU`, the second `2-KOTU - holiday.jpg`, and so on. A leading
`●` means the document in that window has unsaved changes. The module is not named in the title —
the icons carry that, along with a running fact or two about what is open. What each of the three
icons shows is in [9](#9-the-three-icons).

### 1.3 Opening a file

Double-click it in Windows Explorer (if you registered the file type), drop it
onto the KOTU window, or use the **Open file** button in the bottom bar. Dropping a file whose type
does not belong to the module you are looking at opens it in a new window.

---

## 2. Modules

Eight modules. Switch between them from the menu at the bottom left.

| # | Module | Opens |
|---|---|---|
| 1 | All Readable | anything the other file modules can open |
| 2 | Image | `.jpg .jpeg .png .gif .bmp .webp .tif .tiff .ico .psd` |
| 3 | Video | `.mp4 .mkv .avi .webm .mov .wmv .m4v .mpg .mpeg .ts .m2ts .flv .3gp .ogv` |
| 4 | Audio | `.mp3 .flac .wav .ogg .opus .m4a .aac .wma` |
| 5 | Document | `.txt .md .markdown .log .ini .html .htm .pdf .hwp .hwpx .odt .ods .odp` |
| 6 | Archive | `.zip .7z .rar .tar .gz .tgz .bz2 .xz` |
| 7 | H/W Info | no files — live hardware information |
| 8 | Record | no file associations — screen/window MP4 recording or microphone-only WAV recording |

### 2.1 Image

- Move through the folder with `←` and `→`. Files are sorted naturally, so `img2` comes before `img10`.
- **Zoom** with the mouse wheel, from 10% to 800%. The point under the pointer stays put.
  Touch pinch-zoom works too. Scroll bars appear when the picture is bigger than the view.
- **Push the picture around** by dragging it with the left mouse button. It starts only when the
  picture is bigger than the view and only once the pointer has really moved, so double-clicking for
  full screen still works. Mouse only — touch and pen pan the way they always did.
- **Copy the image itself** with `Ctrl+C` while the image canvas has keyboard focus. Click the
  picture to return focus after using the file list. The copy keeps the original pixel resolution
  and displayed rotation; zoom, Fit and panning do not crop or resize it. Animated images copy
  their **first frame as a still image**. This also works for images opened in All Readable.
  File lists, text fields, popups and other focused controls retain their own copy behavior.
  Nothing is copied while loading or when there is no successfully loaded image.
- **Rotate** 90° clockwise with the rotate button or `R`. Rotation is not saved to the file and
  resets when you move to the next picture. Orientation stored in EXIF is applied automatically.
- **Fit** — see [2.9](#29-the-fit-button). The Image module keeps your choice while you browse the folder.
- **Delete** removes the current file to the Recycle Bin and shows the next picture. There is no
  confirmation dialog and no toolbar button — the `Delete` key is the only way in.
- **Print** the picture with `Ctrl+P` or the print button in the bottom bar. Windows brings up its
  own print dialog, with its own preview, where the printer, the paper and the number of copies are
  chosen. The picture goes on one page, scaled as large as the printable area of that page allows
  without cropping it, and the rotation you are looking at — from EXIF or from `R` — is printed the
  same way. Zoom and Fit are screen settings and change nothing on paper. The button is greyed out
  while no picture is open.
- **Set as desktop background** — right-click the picture and choose it. KOTU writes a PNG copy of
  the current file to `%AppData%\KOTU\wallpaper.png` and hands that to Windows with the Fill style,
  which puts the same picture on every monitor; the file itself is untouched, and the rotation you
  are looking at — from EXIF or from `R` — along with zoom and Fit are screen settings that are not
  carried over. The bottom bar reports success or failure in place of the file name until you open
  or move to another picture. The menu appears over the picture only, and the item is greyed out
  while no picture is open.
- Animated GIFs play.
- The bottom bar carries one run of text on the left: the file name, then `width×height`, the kind
  (`JPG 24-bit`), the size, `position/total`, and an EXIF summary (date taken, camera, exposure,
  aperture, ISO, focal length) where the format has one. Everything after the file name is repeated
  in a tooltip, since a narrow window trims it.
- To the right of that run sits the current zoom level — `100%`. The Fit options resize the picture
  without touching that figure, so it stays at 100% until you zoom with the wheel or a pinch.
- A double-click on the picture toggles full screen, as do `Alt`+`Enter` and `Enter`;
  `Esc` leaves full screen ([1.1](#11-screen-modes)).

### 2.2 Video

- Playback uses the bundled libvlc engine. No codec pack is needed.
- **Play/pause** with `Space`, with the ▶ button, or by clicking the picture.
- **Seek** ±5 seconds with `←` / `→`, or drag the seek slider. Seeking happens once, when you let go.
- **Volume** ±5 with `↑` / `↓` or the mouse wheel. `M` mutes. The volume is remembered.
- **Speed**: 0.5× · 0.75× · 1× · 1.25× · 1.5× · 2×.
- **A narrow window drops what it can spare.** Below about 650 px of bottom bar the volume slider
  and the two time labels give up their room so the seek slider keeps its own. Volume is still on
  `↑` / `↓`, the wheel and `M`, and the position of the seek thumb still says where you are.
- **Subtitles** are picked up automatically from the video's own folder — `.srt .smi .ass .ssa .sub .vtt`.
  A file with exactly the video's name wins over a suffixed one (`movie.srt` before `movie.ko.srt`).
  Subtitles that are not UTF-8 are converted from CP949 before playback, so Korean `.srt` and `.smi`
  files display correctly. Press `C` or the subtitle button to switch track or choose **No subtitles**.
- **Resume**: if you watched more than 30 seconds and stopped before the last 3%, the position is
  remembered and playback continues there next time.
- **The whole folder plays as a list.** When a video ends, the next file in the same folder starts
  automatically (in the order the left list shows, so sorting and filters there apply), and playback
  stops after the last one by default. To jump yourself, use the ⏮ ⏭ buttons either side of ▶, or
  `Ctrl+←` / `Ctrl+→` (`PageUp` / `PageDown` do the same); at the ends the button that has nowhere to go
  is greyed out unless **Loop list** is on. Press `L` or the loop button — the leftmost button in the
  bottom bar — to cycle through the three loop modes: **off** (the loop icon with a slash through it, at
  the same brightness as the other two — the button is always live), **Loop list** (after the last
  file the list starts over), and **Repeat this file** (the same file restarts). Right-click the
  button to choose how often either mode repeats — once more, three more times, or forever;
  cycling with the button always enters a mode at forever. Repeating never replays from a resume
  point; every pass starts at 0:00.
  To stop after every file instead, turn **Auto-play next file** off in
  [Settings → Playback](#playback). It only applies while no loop mode is set — a loop mode plays
  on regardless.
- **Zoom** with `Ctrl`+wheel, from 10% to 800%.
- **Fit** — see [2.9](#29-the-fit-button). Each new file starts at Contain again.
- `Alt`+`Enter` and `Enter` toggle full screen; `Esc` leaves full screen ([1.1](#11-screen-modes)).
  In full screen, play, pause, seek, volume, mute and zoom each flash a short caption in the middle
  of the picture.
- **The bottom bar keeps out of the way while you watch.** Once a video has been playing for
  3 seconds without any mouse or touch input, the whole bar — seek slider included — slides out of
  sight. Move the pointer, tap the screen, or bring the pointer near the bottom edge and it comes
  back. In a window, pausing or letting the video end brings the bar back and keeps it there. **In
  full screen it does not**: pausing surfaces the bar, and three seconds later it hides again, the
  same as for every other kind of content in full screen. The mouse pointer itself is never hidden.
- **The display stays awake while a video plays** — no screen saver, no display timeout. Turn it off
  with **Keep the display awake while a video plays** in [Settings → Playback](#playback). Audio
  playback is not affected.
- Press ▶ with nothing open to play a built-in 32-second display-and-speaker test clip.
- When playback actually stops at the end — looping is off and the list is done — resizing the
  window clears the picture to black instead of rescaling the last frame. Press play to start it
  again and the picture returns at the new size.

### 2.3 Audio

- Same transport as Video: `Space`, `←` / `→` (±5 s), `↑` / `↓` and the wheel (volume ±5), `M` to
  mute, `S` for the same six speeds. Clicking the surface also toggles play/pause.
- A live visualization fills the window while a track plays, with the track name above it. The
  **visualizer** button at the right-hand end of the bar picks the style — **Scope** (the default
  waveform), **Spectrum**, **Spectrometer**, **VU meter**, or **Off** for a plain black surface —
  and the choice sticks for next time. Changing the style mid-track re-opens the playback engine,
  so the sound drops for an instant and then carries on from the same spot. Change it while nothing
  is playing and a small chip — *Visualizer: Spectrum* — appears at the bottom of the surface for a
  second and a half, so the choice is visible even with no sound to show it.
- **VU meter** is drawn by KOTU itself rather than by the playback engine: two horizontal bars, left
  and right, with a peak mark that hangs behind the level for a moment. It reads the sound the way
  Windows mixes it for your chosen output device, so anything else playing on the system shows up
  in it too; it runs only while a track is actually playing.
- **The controls stand where Video puts them.** Loop, ▶, the position, the seek slider, the length,
  mute, the volume slider and the speed box occupy the same places in both modules, so nothing
  shifts under the pointer when you go from a video to a track. Audio's own buttons take the
  right-hand end, where Video keeps subtitles and Fit — audio devices first, then the equalizer,
  then the visualizer. The narrow-window rule is the same too: below about 650 px of bar the
  volume slider and the two time labels are hidden.
- **Resume** works exactly as in Video (over 30 seconds played, stopped before the last 3%).
- **The whole folder plays as a list.** When a track ends, the next file in the same folder starts
  automatically (in the order the left list shows), and playback stops after the last one by
  default. ⏮ ⏭ either side of ▶ and `Ctrl+←` / `Ctrl+→` (or `PageUp` / `PageDown`) jump between tracks,
  exactly as in Video. Press `L` or the loop button — leftmost in the bottom bar, as in Video — to cycle through the three loop modes: **off** (the loop icon with a slash through it, at
  the same brightness as the other two), **Loop list** (after the last
  track the list starts over), and **Repeat this file** (the same track restarts). Right-click the
  button to choose how often either mode repeats — once more, three more times, or forever;
  cycling with the button always enters a mode at forever. Repeating never replays from a resume
  point; every pass starts at 0:00.
  **Auto-play next file** in [Settings → Playback](#playback) governs this here too — it is one
  setting shared by Video and Audio.
- `Alt`+`Enter` and `Enter` toggle full screen; `Esc` leaves full screen
  ([1.1](#11-screen-modes)). In a window the bottom bar stays put — the
  playing-video auto-hide above is a Video-module behaviour — but in full screen it hides after
  three seconds like everywhere else, and only the pointer brings it back.
- Press ▶ with nothing open to play a built-in 18-second sample tune.

### 2.4 Document — plain text

In a Markdown file, choose the pencil button to edit, then **Split** to see the source on the left and the formatted preview on the right. The preview updates after you pause typing, including unsaved edits. Choose **Single** to return to the editor alone.

The installed app keeps a local recovery copy of unsaved text after a pause in typing, protected for your Windows account. After an unexpected exit, open **Start → Document** without a file. Choose **Recover** and select a draft. It opens as an untitled copy. Save it to a location you choose. The last few edits may be missing. Recovery supports up to 1,048,576 characters and is unavailable in Standalone.

- `.txt .log .ini` open in an editable text box. `.html .htm` open as a rendered web
  page first (see below); the view button takes you to the source.
- **Document controls appear on the bottom bar**, just right of the window's menu
  and **Open file** buttons. They include **New text file**, **Save**, **Print** and the **view**
  toggle. Opening a document is the window's own **Open file** button — a document with unsaved
  changes still asks before it gives way. *New text file* is always available. With nothing open
  it starts an empty `Untitled` document in place; while a document or PDF is open it leaves that
  window exactly as it is — edits and all — and opens the new `Untitled` document in a new window.
- Further right, past the file name, the bar shows the unsaved mark, then the two display toggles
  (**Line guides** and **Paragraph marks**), the PDF page count, the zoom percentage and the
  **Fit** control. The toggles and the zoom button are always there and simply grey out where they
  do not apply.
- **Every text document has an edit mode and a view mode.** The bottom bar names the current state as
  **Editing** or **Viewing**; the button immediately to its right shows the action it will take and its
  tooltip says **Switch to view mode** or **Switch to edit mode**. On a narrow window the state text
  hides first while the button remains available. In view mode the editor is locked so nothing changes while you read, and
  the editing marks go with it: **the caret, the guide lines and the `¶` marks all disappear** and
  the two display toggles grey out until you switch back, which leaves the text on its own to read.
  You can still select and copy, and save any edits you made earlier. For
  Markdown and HTML the view mode is a rendered view, described below. The button is greyed out
  only when nothing is open, for PDFs (always view-only) and for files opened read-only (over about 1 MB of text).
- **Markdown is rendered.** A `.md` or `.markdown` file opens as a formatted preview — headings,
  bold and italic, inline code and code blocks, lists, quotes, horizontal rules, links and pipe tables — and the
  view button switches between that preview and the editor. The preview is built
  from what is in the editor at the moment you switch, so unsaved edits show up in it; anything the
  renderer does not know stays as it was written. Markdown files over about 1 MB of text open
  straight in the editor, and at that size the view button locks the editor instead of rendering
  the preview.
- In a formatted Markdown preview, use the up and down arrows to scroll in small steps, or `Page Up` and `Page Down` to move a screen at a time. `Home` and `End` go to the beginning and end. `Ctrl+0` resets document zoom to 100%.
- **Markdown tables** use a header and a matching separator row (at least three hyphens per cell).
  Colons select left, center or right alignment for the whole column. Missing body cells are empty;
  extra cells are ignored. Cells wrap within the document width and support the same emphasis,
  links and single-backtick code as other text. Use `\|` for a literal pipe; pipes inside paired
  single-backtick code stay in the cell. Printing breaks tables between rows; headers are not repeated. Very large tables print as source text to keep print preparation responsive.
  A body line without pipes is one cell. End the table with a blank line before an ordinary paragraph.
- **HTML is rendered too.** A `.html` or `.htm` file opens as a real web page first, and the
  view button switches to the source editor and back. HTML files over 4 MB are view-only: the page
  renders in full, but the editor stays empty and the view button is greyed out. The page is rendered
  from the saved file on disk — relative images and stylesheets next to it work, and unsaved edits
  stay in the editor until you save and switch again. It is a viewer, not a browser: scripts inside
  the page do run (so reports that build their content with JavaScript render in full), but links
  that lead outside your files do nothing, nothing opens a new window, and script dialogs are
  silently ignored. The page follows the shared document zoom, and printing stays the source text,
  exactly as in edit mode.
  Rendering uses the WebView2 runtime that ships with Windows 11 (on older Windows 10 it may not
  be installed); without it the view button falls back to the locked source view and the bottom
  bar says so after the file name.
- The encoding is detected (UTF-8 with or without BOM, UTF-16, otherwise CP949) and kept on save,
  as is the line ending style (CRLF or LF).
- `Ctrl+S` saves. The save button stays disabled until there is something to save, and
  **N changed** (e.g. `12 changed`) appears in the bottom bar while there is — N sums, over
  each edited spot, the larger of the characters removed and inserted there.
- Closing or switching away with unsaved changes asks first: **Save** / **Don't save** / **Cancel**.
- Text files larger than about 1 MB of text open read-only: KOTU shows the first 1,048,576 characters so the
  window stays responsive, and editing, saving, and full printing are off for that view (a notice at the top
  says so). Files larger than 4 MB are cut at 4 MB before that.
- `Tab` inserts a tab character in the editor.
- The text fills the full width of the window. To make it larger or smaller, zoom with
  `Ctrl`+wheel — 20% to 500% of the normal size, 10% per notch — or with `Ctrl`+`+` / `Ctrl`+`-`
  on the same scale (the numpad keys work too, holding a key repeats, and the keys work even while
  the cursor is in the editor); `Ctrl`+numpad `*` puts the zoom back to 100%. The current level
  shows in the bottom bar as a button: press it for a list of set levels — 20%, 50%, 75%, 100%,
  125%, 150%, 200% and 500% — and pick one. One level applies everywhere: it is remembered across
  files, windows and restarts. Zooming never touches the file itself. **The rendered Markdown view zooms with the
  same keys and the same `Ctrl`+wheel on the same scale**, so switching between the preview and the
  editor keeps the size you set; the text still wraps to the width of the view at every level, so
  nothing scrolls sideways.
- Very faint guide lines mark the top and bottom of each line of text, `¶` marks a line break and
  `·EOF` marks the end of the file. They are drawn over the text and never become part of it.
  **Two toggle buttons at the right of the bottom bar, just after the unsaved mark, turn them off
  and on** — *Line guides* for the lines, *Paragraph marks* for `¶` and `·EOF`. Either one takes
  effect as you press it and is remembered for next time. The pair is always in the bar; it works
  while you are editing and greys out everywhere the marks are not drawn — view mode, the rendered
  Markdown and HTML views, and PDFs. What you set is kept while you read, so switching back to
  editing brings the guides and marks back exactly as you left them.
- **Fit** — see [2.9](#29-the-fit-button). Text and Markdown documents offer three of the four
  options.
- **Print** with `Ctrl+P` or the print button in the bottom bar — the same Windows print dialog as
  for pictures and PDFs, with its own preview and the same page-range option. The text prints in
  the editor's Windows default font at its normal size — the on-screen zoom never changes the
  printout — with no headers, footers or page numbers, filling the printable area of the chosen
  paper. Long lines wrap with conservative width limits, which can produce shorter lines and more
  pages than expected from the screen. Tabs print as spaces, and a long file simply continues
  onto the next page. What prints is the text as it stands in the editor, saved or not: a new
  unsaved document prints too, under the name `Untitled`. Very large files (over about 1 MB of
  text) print a single notice page instead of the document.
- **Markdown prints the way you are looking at it.** From the preview it prints rendered — heading
  sizes, code block backgrounds, list indents and quote bars are kept, and links print as ordinary
  black text since there is nothing to click on paper. Each block stays whole on its page, and a
  code block taller than one page carries on to the next. From the editor it prints as the plain
  text described above. Whichever view you started the print from is what the whole job uses, even
  if you switch views while the print dialog is open. When the preview is not available or cannot
  be built — a very long file, for instance — the plain text rules above apply instead.

**Before it writes.** When there is anything to be careful about, saving stops and asks first:

- the file changed on disk after you opened it — *File changed on disk*, with **Overwrite** or
  **Cancel** (Cancel is the default);
- saving cannot reproduce the original bytes exactly, because the file mixes CRLF and LF line
  endings or contained bytes that could not be decoded — *Saving will normalize this file*, with
  **Save anyway** or **Cancel**;
- your text no longer fits the file's original CP949 encoding — *Encoding change required*, with
  **Save as UTF-8** or **Cancel**.

After writing, KOTU reads the file back and compares it. If the copy on disk does not match,
*Save verification failed* offers **Retry**, **Save as...** or **Cancel** — your text stays in the
editor either way.

### 2.5 Document — PDF

- Pages scroll continuously in one column. The bottom bar shows `current / total` as you scroll.
  There are no page-forward or page-back buttons.
- The wheel scrolls; `Ctrl`+wheel zooms around the pointer, about 10% per notch. Touch pinch-zoom
  works. `Ctrl`+`+` / `Ctrl`+`-` zoom in the same steps around the centre of the view (the numpad
  keys work too; hold to repeat), and `Ctrl`+numpad `*` goes back to the actual size — the same as
  picking **Original** from the Fit button.
- **Push the pages around** by dragging with the left mouse button, whenever there is anything to
  scroll to. Mouse only — touch and pen pan the way they always did.
- The keyboard scrolls too: `↑` `↓` move about an eighth of the view, `Page Up` `Page Down` move
  about a full screen, and `Home` `End` jump to the start and the end of the document. Holding a key
  keeps scrolling. The zoom level never changes, and `←` `→` are not used.
- **Fit** — see [2.9](#29-the-fit-button). Zooming by hand releases the fit.
- **Print** with `Ctrl+P` or the print button in the bottom bar — the same Windows print dialog as
  for pictures, with its own preview. Every page prints by default; a **page range** typed in the
  dialog (for example `2-5, 8`) prints just those pages, while the preview keeps showing the whole
  document. Each PDF page goes on its own sheet, scaled to fit the printable area of the chosen
  paper, and is rendered for paper — up to 300 DPI — no matter the zoom or Fit on screen. Pages are
  prepared one at a time, so a document hundreds of pages long prints without loading them all at
  once, and a password-protected PDF prints without asking for the password again while it is open.
  The button is greyed out while there is nothing to print.

### Document — HWP pages and office text previews

- HWP 5.x files open in page view with tables and embedded images. Use the bottom bar to turn pages
  or choose **Original**, **Contain**, **Fit width** or **Fit height**, as you would for a PDF.
- In page view, `Page Up` and `Page Down` turn pages even after you click the file name or an empty part of the bottom bar. Use `↑` and `↓` to scroll within a page taller than the window. Click the search field to type a query.
- Choose **Text view** in the bottom bar to select and copy HWP text. `.hwpx`, `.odt`, `.ods` and `.odp`
  open directly as text previews. **Copy text** copies the displayed text and `A−` / `A+` change its size.
- OpenDocument previews label saved page breaks in ODT files and number ODP slides. They can show embedded chart titles and data. ODP slides can show grouped text boxes and charts in their saved positions when the group has no transforms. In ODT and ODS, choose Chart view to see supported bar charts, line charts and pie charts with one data series of up to eight values. Text view can show the StarMath notation or plain text saved with an embedded formula. Some objects and formatting may be omitted. Showing a search match switches to text view. ODS cells show saved results or a notice if a formula has no saved result. KOTU does not recalculate formulas.
- HWP 3.x and encrypted, DRM-protected or distribution-only documents are not supported. Very large previews
  stop at 200,000 characters and say so on screen. KOTU never uploads or modifies these documents.
- **Settings → Credits** identifies Hancom's public HWP document file specification for text previews
  and the rhwp renderer for page previews. The full bilingual format notice is included with the app.

### 2.6 Archive

Select one text file, image or PDF and choose **Preview** to read it in KOTU. Use **Previous** and **Next** to turn PDF pages. Choose **Close preview** to return to the list. The size limit is 1 MiB for text and 32 MiB for images and PDFs.

When you open an archive, look for the zipped folder icon above the list. The header shows the archive name and your current path. A label such as **ZIP archive · 1 file** counts only the folders and files at that level. Hover over a shortened path to see it in full.

**Back**, **New archive**, **Extract...** and **Extract here** are in the bottom bar, followed by the status. During long operations, a progress bar and **Cancel** appear there too. Print and Fit do not apply to archives.

- **Browse without extracting**: open an archive and its contents are listed with **Name**, **Size**
  and **Modified**. Double-click a folder to go in, `U` or the **Back** button to come back out.
- **Back** is always available. Inside a folder it goes up one level; at the top of the archive it
  closes the archive and returns you to the module's file browser. (`U` only ever means "up one
  level", so at the top of the archive the key does nothing while the button still closes.)
- Double-click a file inside the archive to open it with your default Windows app. Only that one
  file is extracted, to a temporary folder.
- **Extract here** (`E`) unpacks the whole archive next to itself, into a folder named after it.
  If the archive already has a single top-level folder, no extra wrapper folder is made. If the
  target name is taken, ` (2)`, ` (3)` … is appended.
- **Extract...** (`T`) asks for a destination folder and unpacks only the selected rows — or
  everything, if nothing is selected.
- After a successful extraction, KOTU opens one Windows Explorer window at the result folder.
  A multi-archive batch still opens only one window; **Open folder** in the result list can reopen
  any individual result.
- **New archive** (`C`) creates a **ZIP** or a **7z**. A password is optional; 7z also encrypts the
  file names inside, ZIP does not. It is in the bottom bar, so it is there even when no archive is
  open and the centre is showing the file thumbnails.
- Drop files or folders onto the window to compress them — the same New archive dialog appears.
- Archives that need a password ask for one when you list or extract them.
- ZIP files with broken Korean file names are re-read as CP949 automatically.
- Long operations show a progress bar and a **Cancel** button.
- All eight listed formats can be extracted. Only ZIP and 7z can be created.

### 2.7 H/W Info

The centre of the window is the sensor grid; the two side panels carry the rest.

- **Centre** — a tile per sensor, ten of them, each covering the last 30 seconds:
  CPU Temp, CPU Power, CPU Load, CPU Clock, GPU Temp, GPU Power, GPU Load, RAM, Fan, SSD Temp.
  **Click** a tile to select it — up to two at a time; picking a third releases the oldest.
  **Drag** a tile to reorder the grid. The tiles are square, and the grid is 4 columns wide with
  both sidebars docked, 6 with one and 8 with none.
- **Left panel** — up to two enlarged graphs, one per selected sensor, covering the last 10 seconds.
- **Right panel** — the specification list, scrollable: CPU, GPU, RAM, Motherboard, Storage,
  Network, System.
- **Bottom bar** — two long graphs of the same selected sensors, covering the last 5 minutes at
  every refresh setting. The graphs stretch to share the full width of the bar — nothing is
  reserved to the left of them — and each writes the length of that window centred underneath.

The two panels are the ordinary side panels: `F11`, `F12` and the edge buttons drive them exactly
as in the file modules, and the module opens with both docked. Close them and the sensor
grid takes the whole window.

Every graph writes its channel name and its current value along the top. Where there is room for
them, the tiles and the enlarged graphs also label the top of the scale, prefixed so it cannot be
misread as the current value — `max 100%`, `max 100°C`, `max 5000MHz` — and the length of the time
window in the bottom right corner. The two graphs in the bottom bar are too shallow for the scale
label, but they do carry the window length, centred rather than in the corner.

Controls:

| Control | Key | What it does |
|---|---|---|
| Copy all | `C` | puts the whole specification list plus every current sensor value on the clipboard as text |
| Sensor refresh interval | `I` | 50 · 200 · 500 · 1000 · 2000 · 5000 ms. Default 500 ms. 50 ms costs noticeably more CPU |
| Graph size | `Ctrl` + `+` / `-` | one step bigger / smaller text and lines on every graph, Small ↔ Medium ↔ Large (numpad `+` / `-` work too; `Ctrl`+wheel over the graphs does the same, wheel up = bigger) |
| Graph size reset | `Ctrl` + numpad `*` | back to Medium |
| Always on top | `P` | pins the window over other windows and shrinks it once to the smallest window size — grow it back freely; unpinning leaves the window as it is |
| Screen mode | `Enter` / `Alt`+`Enter` / `Esc` | toggle or leave full screen, as in every other module ([1.1](#11-screen-modes)) |

The graph size steps affect the text and line thickness of every graph — the two long graphs in the
bottom bar, the ten centre tiles and the enlarged graphs in the left panel. The graphs themselves
keep their sizes: tiles stay square at the width the grid gives them.

The selected sensors are also what this window's tray icon displays. Selection, tile order and graph
size belong to each window separately; the most recent change is what a newly opened window starts from.

CPU temperature, CPU power, fan speed and drive temperature need administrator rights — and the CPU
and fan readings additionally need **PawnIO**, a separately installed signed kernel driver that
LibreHardwareMonitor uses instead of bundling one of its own (KOTU does not install it for you).
When these sensors cannot be read, a line saying why appears just above the bottom bar: without
administrator rights it offers **Restart as admin**, and when the program is already elevated but
PawnIO is missing it offers a **Get PawnIO** download link instead. CPU clock is the one exception —
when it cannot be read directly, KOTU falls back to an approximate reading based on Windows
performance counters, which needs neither administrator rights nor PawnIO.
Restarting is a whole-program affair — every KOTU window closes and the program starts again with
administrator rights — so KOTU notes which windows were open and brings the same set back: same
modules, same files, same positions and sizes. Cancelling the Windows prompt changes nothing.

### 2.8 All Readable

One module that opens every file type the other modules handle. When you open a file, the centre
view and the bottom bar become that module's own; the window, the side panels and the tray icon stay
with All Readable. Ctrl+S in a text file, `E` in an archive and so on all keep working.

All Readable deliberately does not register file associations — double-clicking a file in Windows
Explorer still opens its dedicated module.

### 2.9 The Fit button

Image, Video, PDF and text documents share one Fit control with four options:

| Option | Result |
|---|---|
| **Original** | the original size, one image pixel per screen pixel. The button then shows a small `1:1` box |
| **Contain** | the whole thing fits in the view. Never enlarged — smaller files stay at their own size |
| **Fit width** | fills the width; the other axis scrolls |
| **Fit height** | fills the height |

Clicking the body of the button re-applies the option you last chose (`F`). Clicking the arrow opens
the list. `A` jumps straight to **Original**. A new picture, video or PDF starts at Contain, so the
whole page or frame is visible.

If a PDF fills or is wider than the window in Fit width, Original or another enlarged mode, it starts at the page's
left edge instead of hiding that edge behind a black leading margin. Pages that fit remain centred.

**In a text or Markdown document** — while you edit, while you read the locked view, and in the
rendered Markdown view alike — the first three options are live and **Fit height** is greyed out,
since a document has no fixed height to fit. The text already wraps to the width of the view, so
all three come to the same thing: the document goes back to 100%. Which one you picked is what the
button then shows, and a document opens showing **Original**.

While nothing is open — the window is showing the file browser — the Fit control stays on the bar
with the same neutral Fit icon used by the other modules, but is greyed out; it comes alive when a
file opens.

### 2.10 Record

Choose **Video and camera**, select a display or open window, then use **Video record**. Use
**Camera record** for the independently selected camera. Video is saved as H.264 MP4 at 30 fps
in the **Save folder** shown in the settings. The microphone and system audio choices are optional;
uncheck both for silent video. System audio includes other apps playing through the selected output.
Use **Audio (microphone)** to select a microphone and **Audio record** to save only that microphone
as 48 kHz, 16-bit mono WAV. This module does not register file associations; saved MP4 and WAV files
open in Video and Audio.

Use **Stop and save** to finish, or **Discard** to remove the current recording. After saving, use
**Open folder** to locate it. KOTU waits for recording finalization before publishing the file and
uses a temporary sibling file so a failed or discarded recording does not replace an existing file.
While recording, closing the window, switching modules, or opening Settings asks whether to stop and
save, discard, or keep recording. Screen capture requires the x64 Microsoft Visual C++ 2015–2022
Redistributable and Windows Media Foundation; Windows N/KN may need the Media Feature Pack. Window
capture requires Windows 10 version 1903 or newer and the selected window kept open and restored.
If the selected window does not supply its first frame within five seconds, recording stops with
an explanation. Show or restore the window, then try again.
Microphone access follows Windows privacy settings. Protected content, device/display removal, or
sleep can interrupt capture. A forced app termination can leave an unfinished temporary file, and
an incomplete MP4 is not guaranteed to be playable.

---

## 3. Keyboard shortcuts

### 3.1 Global

These work in every module.

| Key | Action |
|---|---|
| ``Alt+` `` | open the menu (bottom left) |
| `F11` | left panel open / closed |
| `F12` | right panel open / closed |
| `Enter` | toggle full screen when the focused control does not need Enter ([1.1](#11-screen-modes)) |
| `Alt`+`Enter` | toggle full screen, including while typing in a document (see below) |
| `Esc` | one step back: leave full screen, leave the Open file browser, or close the open file |
| `Shift+N` | new window of the module you are looking at |
| `Ctrl+S` | save (text document) |
| `Ctrl+P` | print what you are looking at (picture, PDF or text document) |
| `Browser Back` | go back one step — see [3.6](#36-going-back) |

``Alt+` ``, `F11` / `F12` and `Ctrl+P` work even while you are typing in a text box.
`Alt`+`Enter` also works in document text and the document's Find field, in Document or All Readable;
composition and popup controls retain their input. Other text fields keep their own shortcuts.
These keys produce no character of their own, so nothing is taken away from the text — pressing
`Ctrl+P` mid-edit prints the document just as it stands. Plain `Enter` does
give way to typing — in a text document it is a line break — and `Shift+N` gives way as well.

`Esc` undoes one layer per press: leave full screen, then the Open file browser, then the
file itself. Closing the file this way lands on the module's own browser with **both sidebars
open** — the same screen as starting the module from the menu — so a file opened straight from
Windows Explorer is one `Esc` away from the standard screen. A document with unsaved changes asks
before closing. Where `Esc` already means something it keeps that meaning first: it cancels a
rename, it clears the cut-mark in the file browser, and an open dialog takes it for itself.

While the **Open file** browser is up, `Esc` skips the screen mode step and closes the browser
first, even from full screen — the browser is a layer over everything else, and it comes off before
anything underneath it moves.

There is no keyboard shortcut for switching module or for opening Settings — both live in the menu
at the bottom left. Switching module from the menu always arrives with both sidebars open. Choosing
the module you are already in changes nothing.

### 3.2 Panels: how `F11` and `F12` behave

`F11` drives the left panel, `F12` the right one. One press opens the panel as a sidebar; the next
press closes it. That is the whole story — there is no hold, double-press or translucent variant.
Press both keys and both sides toggle, in any order.

**Panels and full screen are independent.** The window keeps the arrangement you set when you
enter or leave full screen. Whatever was on screen when you pressed is what the panel key toggles.
Switching to another module reopens both panels.

When a panel opens, a short hint appears next to it on a small dark plate, so it stays readable
over whatever is behind it — *Sidebar - press F11 or the pin button to close* — and fades after a
couple of seconds.

The panels answer these keys in every view mode, full screen included — and on almost every screen:
the unsupported-file notice and a new unsaved document included. With no file open the left panel
shows the folder you last browsed — on the notice it lists files of every type — and the right
panel says *No file open*.

**Settings is the one exception.** It has no side panels at all: `F11`, `F12` and the edge buttons
do nothing there, and any panel that was open slides away when you enter Settings. The only way out
is to pick a module, which starts that module the standard way — both sidebars open.

Inside the Open file browser, `F11` and `F12` do nothing; `Esc` gets you out.

`Enter`, `Alt`+`Enter`, `Esc` and the screen mode button behave the same in all eight modules — they
belong to the window, not to the module.

### 3.3 Letter keys, per module

Only one module is on screen at a time, so the same letter can mean different things in different
modules. Letter keys give way to typing: they do nothing while the text cursor is in an editable
box or while you are typing to jump through the file list.

| Module | Key | Action |
|---|---|---|
| Image | `R` | rotate 90° clockwise |
| Image | `A` | Original |
| Image | `F` | re-apply the last Fit option |
| Image | `←` `→` | previous / next file in the folder |
| Image | `Delete` | move to the Recycle Bin |
| Image | `Ctrl+P` | print the picture |
| Video | `Space` | play / pause |
| Video | `←` `→` | back / forward 5 seconds |
| Video | `Ctrl+←` `Ctrl+→` · `PageUp` `PageDown` | previous / next file (the order shown in the left list) |
| Video | `↑` `↓` | volume |
| Video | `M` | mute |
| Video | `S` | playback speed |
| Video | `C` | subtitles |
| Video | `L` | cycle the loop mode (right-click the button for repeat counts) |
| Video | `A` | Original |
| Video | `F` | re-apply the last Fit option |
| Audio | `Space` | play / pause |
| Audio | `←` `→` | back / forward 5 seconds |
| Audio | `Ctrl+←` `Ctrl+→` · `PageUp` `PageDown` | previous / next track (the order shown in the left list) |
| Audio | `↑` `↓` | volume |
| Audio | `M` | mute |
| Audio | `S` | playback speed |
| Audio | `L` | cycle the loop mode (right-click the button for repeat counts) |
| Document | `Ctrl+S` | save |
| Document | `Ctrl+P` | print the PDF or the text |
| Document | `Ctrl` + `+` / `-` | zoom one step in / out (numpad `+` / `-` work too; hold to repeat) |
| Document | `Ctrl` + numpad `*` | back to 100% |
| Document | `A` | Original |
| Document | `F` | re-apply the last Fit option |
| Document | `↑` `↓` | scroll within an HWP page or move about an eighth of a screen in a PDF |
| Document | `Page Up` `Page Down` | turn HWP pages or scroll about one screen in a PDF |
| Document | `Home` `End` | start / end of the PDF |
| Archive | `E` | Extract here |
| Archive | `T` | Extract... (choose a folder) |
| Archive | `C` | New archive |
| Archive | `U` | up one level inside the archive |
| H/W Info | `C` | Copy all |
| H/W Info | `I` | sensor refresh interval |
| H/W Info | `Ctrl` + `+` / `-` | graph size one step up / down (numpad `+` / `-` work too) |
| H/W Info | `Ctrl` + numpad `*` | graph size back to Medium |
| H/W Info | `P` | always on top |

`Space` gives way in the same manner as the letter keys. While the file list, the folder tree or the
centre thumbnails have the focus it no longer starts or stops playback in Video and Audio; in the
file list and in the thumbnails it toggles the focused item's check without changing selection.

### 3.4 In the file browser

| Key | Action |
|---|---|
| `Enter` | open the current item or batch; checked files in the current view take priority over selection |
| `Space` | check or uncheck the focused item, keeping selection unchanged |
| `F2` | rename the selected item (nothing selected: nothing happens) |
| `Delete` | move to the Recycle Bin |
| `Shift+Delete` | delete for good, after a confirmation |
| `Ctrl+C` / `Ctrl+X` / `Ctrl+V` | copy / cut / paste |
| `Ctrl+A` | select all |
| `Ctrl+Shift+N` | new folder |
| `Esc` | clear the dimming left by `Ctrl+X` (the clipboard keeps its contents); with nothing to clear, the window rule applies — see [3.1](#31-global) |

### 3.5 Mouse and wheel

| Where | Input | Action |
|---|---|---|
| Image | wheel | zoom, 10%–800% |
| Image | left-button drag | push an enlarged picture around |
| Image | double-click | full screen |
| Video | wheel | volume |
| Video | `Ctrl`+wheel | zoom, 10%–800% |
| Video | click | play / pause |
| Audio | wheel | volume |
| Audio | click | play / pause |
| PDF | wheel | scroll |
| PDF | `Ctrl`+wheel | zoom |
| PDF | left-button drag | push the pages around |
| Text document | wheel | scroll |
| Text document | `Ctrl`+wheel | zoom the text, 20%–500% — editor and Markdown view alike |
| H/W Info graphs | `Ctrl`+wheel | graph size, Small ↔ Medium ↔ Large (wheel up = bigger) |
| File browser, side panels | wheel | scroll |
| File browser | double-click | open (folders: go in) |
| File browser | `Shift`+double-click | open in a new window |
| File browser | right-click a file | Open in new instance · Cut · Copy · Rename · Delete |
| File browser | right-click a folder | Cut · Copy · Paste · Rename · Delete |
| File browser | right-click empty space | New folder · Paste · Refresh |
| File browser | drag | move within a drive, copy across drives. `Ctrl` forces copy, `Shift` forces move |
| Anywhere | back button (the thumb button) | go back one step — see [3.6](#36-going-back) |
| Anywhere | forward button (the other thumb button) | while browsing, return to the folder you came back from |
| Near the bottom of the left or right window edge | move the pointer | a narrow edge button appears — see [4](#4-side-panels) |

The wheel never zooms thumbnails, and it never zooms while the pointer is over a side panel — it
scrolls there.

### 3.6 Going back

The mouse back button, and the `Browser Back` key on keyboards that have one, undo one step at a
time, in this order:

1. **leave full screen** ([1.1](#11-screen-modes));
2. leave the Open file browser, returning to the arrangement you had;
3. while browsing with nothing open, go back to the folder you were in before;
4. close the file and go back to the module's own browser, keeping the side panels as they were.

With nothing left to undo they do nothing. The mouse button works everywhere; the key gives way to
typing, like the letter keys. The **forward** thumb button undoes step 3 — it returns to the folder
you came back from — and has nothing to do with the other steps.

While the Open file browser is up, step 1 is skipped and the browser comes off first, exactly as
with `Esc`.

Step 4 is the one place going back and `Esc` differ: going back keeps the panels exactly as they
were, while closing with `Esc` arrives with both sidebars open — the standard module screen.

---

## 4. Side panels

**The left panel** holds, from top to bottom:

- the path bar, with the **Up** button, a **Home** button, the current folder and a **Filter** list;
- a tree of drives and folders, opened at the folder of the file you have open;
- a row of five column headers — **Name**, **Type**, **Size**, **Created**, **Modified** — all the
  same width;
- the file list for that folder.

**Home** goes to your user folder. It is always live, and does nothing when you are already there.

**The right panel** describes the file you have open — whatever the module knows about it, or
otherwise its name, size, date and folder. You can drop a file onto this panel to open it.

In H/W Info the same two panels carry that module's own content instead — the enlarged graphs on
the left, the specification list on the right. Everything below applies there unchanged.

Ways to bring a panel up:

- `F11` / `F12`, as described in [3.2](#32-panels-how-f11-and-f12-behave);
- the **edge button** — move the pointer close to the left or right edge of the window, near the
  bottom, and a small **pin** button appears just over the bottom bar. It opens that side as a
  sidebar, and closes it again if it already is one — the same toggle as the key.

Opening a module (rather than opening a file directly) starts with **both sidebars open**. A file
opened straight from Windows Explorer starts with no panels, so nothing covers what you came to
see. Press `Esc` when you are done and the file closes onto that standard screen — both sidebars
and thumbnails — as if you had started the module from the menu.

Entering or leaving full screen keeps the panel arrangement ([1.1](#11-screen-modes)). Use
`F11` / `F12` to toggle either panel ([3.2](#32-panels-how-f11-and-f12-behave)).

---

## 5. The built-in file browser

Subfolders use the **List** or **Preview** view saved for the nearest parent folder unless they have their own saved view. If no folder in the path has a saved view, KOTU opens the Preview grid.

Right-click a folder and choose **Size changes…** to save the first complete count. Open it again to see the net change and up to ten files with the largest changes. A move counts as a removal and an addition. Choose **Use current as baseline** to start a new comparison.

Choose **Search subfolders…**, combine part of a name, extensions such as txt and md, byte sizes and modified dates (yyyy-MM-dd), then press **Search**. Changing a filter updates the results. Select a match and choose **Open file** or **Go to folder**. The local search skips online-only entries and links and shows up to 10,000 files.

Check two images or two text files, right-click either file and choose **Compare…**. Zoom both images with the slider and drag either preview to pan both. Choose **Fit** to reset. Text comparisons show additions, removals and edits with line numbers. Clear **Changes only** to see surrounding lines.

Right-click a folder and choose **Largest items…** to see its ten largest immediate files and
folders together. Each folder includes the files beneath it. The central **List** view also
calculates folder totals in **Size**, including the summary in a narrow list. Hide Size in
**Columns** to stop automatic calculation for that list.

These sizes add file lengths, including hidden files and all file types, even when the browser
filters them out. They can differ from space physically occupied on disk. Links, cloud-only items and unreadable contents are skipped. In List view, an asterisk marks a partial total. An empty folder shows **0 B**. If items were skipped, a zero total reads **\* 0 B**. Narrow Size columns round values and show **N/A** for unavailable sizes. Hover over the size or summary for the byte count and a breakdown of skipped items. KOTU saves folder totals for local drives on this PC. When you reopen the app,
it checks the change history on local NTFS drives. If just one file changed size
while KOTU was closed, it can check that file alone to update totals and rankings. If the history is missing or incomplete, checking file information again
can take longer. Folders over the cache limit may need a full scan. Use **Refresh** if a change is missing. Closing the ranking window cancels its request.

In the centre **List** view, choose **Columns → Details** to show extra file information. It is off
by default; **Restore default layout** turns it off again. The column keeps the existing row
height, selection, checks and scroll position. In a narrow list its value joins the existing
summary line, with an ellipsis when needed. Details cannot be used for sorting.

For saved `.txt .md .markdown .log .ini .html .htm` files up to **4 MiB**, Details shows logical
lines, including an empty line after a final line ending. These are file lines, not wrapped or
rendered lines or unsaved edits. ZIP files show a rounded percentage: archive size divided by
uncompressed size, so values above 100% are possible. For 7z and RAR, the value becomes available
after you successfully open the archive in the same window. It can remain after closing the
archive, until the file changes or you refresh. Unsupported, unavailable and online-only values
stay blank; browsing does not open 7z/RAR archives or ask for their passwords.

For online-only files, previews and details may be blank or show only a cached thumbnail. Opening a file yourself may download it from the cloud.

Open a module without a file and the window becomes a file browser: folder tree and file list on the
left, thumbnails in the centre, and file information on the right — both panels are open to start
with. The thumbnails are square, and the
grid is 4 columns wide with both sidebars docked, 6 with one and 8 with none. Image files show a
real miniature; text documents — `.txt .md .log .ini .html` and friends — show the first lines of
their content, loaded in the background so the grid never waits; everything else shows its
extension on the module's colour. Audio files add their own facts under the tile — the playing
length, the bit rate, the sample rate and the number of channels — printed on the album art when
the file has one, and on the extension tile when it has not.

- **Each row in the left panel is two lines** — the file name on the first, and on the second its
  size, one fact from the file's own module — playing length for video and audio, resolution for an
  image, page count for a PDF, text encoding for a document, compression ratio for a ZIP — and the
  dates it was created and last modified, both written as `26-08-19`. Point at a row and the tooltip
  repeats the same values with labels such as **Size:**, **Length:**, **Created:** and **Modified:**
  in front of them, with the dates in full, so the two dates cannot be mistaken for one another.
- **Checkboxes** mark items for batch actions independently of the selection highlight. Clicking a
  checkbox toggles that item's check; `Space` toggles the focused item's check. The left list and
  centre thumbnails share the same checks.
- **Batch file actions** use checked items in the current view when any are checked; otherwise they
  use the selection. This applies to opening, copying, cutting, deleting and dragging. Checks hidden
  by a filter remain stored but are excluded from these actions.
- **Sort** with the five column headers over the list — **Name**, **Type**, **Size**, **Created**,
  **Modified**. Clicking one sorts by it; clicking the one you are already sorted by reverses the
  order, and a small arrow in the header says which way. Names count up, sizes and dates count down.
  Your choice, direction included, is remembered.
- **Filter** by extension, or **Show all**. The Filter button says how many files are hidden.
- **Show hidden and system files** sits at the bottom of the same Filter menu, below a separator.
  It is off to start with, it is remembered, and it applies to the file list and to the folder tree
  alike.
- **Select** several files with `Ctrl`+click, `Shift`+click or `Ctrl+A`.
- **Copy, cut and paste** with `Ctrl+C` / `Ctrl+X` / `Ctrl+V`. Cut items go half-transparent in
  every KOTU window until you paste them; `Esc` clears that mark without emptying the clipboard.
- **Drag** files to another folder, another KOTU window or Windows Explorer. Within one drive that
  moves them, across drives it copies; hold `Ctrl` to copy or `Shift` to move regardless.
- **Rename** with `F2` or the right-click menu. `Enter` confirms, `Esc` cancels. A name that is
  empty, already taken or contains characters Windows refuses is not committed — the old name comes
  back and a short message says why.
- **Delete** with the `Delete` key or the right-click menu. Files go to the Recycle Bin, without a
  confirmation prompt.
- **Delete for good** with `Shift+Delete`. This one does ask — *Permanently delete this item?*, or
  *these n items?* — with **Delete** and **Cancel**, and Cancel is the button `Enter` presses. It is
  not in the right-click menu; the key is the only way in.
- **New folder** with `Ctrl+Shift+N` or the right-click menu on empty space. It is created and put
  straight into rename mode.
- **Open in a new window** with `Shift`+double-click, or **Open in new instance** from the
  right-click menu.
- **Open several at once**: check a few files, select an item, then press `Enter`. With no checks in the current view,
  select the files and press `Enter`, or double-click one of them. The
  first opens the way a single file would; the rest each get their own window. Ten at a time is the
  limit — beyond that KOTU opens the first ten and says so. Folders are left out of this; a
  selection of folders alone behaves as before.

### Copying, moving and clashing names

Everything below applies to dragging, to `Ctrl+V` and to the **Paste** entries alike.

- When the destination already holds something of the same name, KOTU asks — *Replace or skip
  files*, with **Replace**, **Keep both** and **Skip**. `Enter` picks Replace. For folders, Replace
  merges the contents in rather than wiping the folder first, and files inside get the same three
  choices. Keep both appends ` (2)`, ` (3)` … as usual.
- With more clashes still to come, **Do this for all remaining conflicts** appears. It applies to
  whichever of the three buttons you press, and only for that one operation.
- `Esc` cancels. Whatever was already moved or copied stays where it went, and a short message says
  how far it got — *Move cancelled - 3 of 12 completed*.
- From three items up, a live message counts the work off — *Copying 3 of 12...*. One or two items
  finish too quickly to bother.
- If something cannot be done because Windows refuses permission, KOTU says *Access denied* and
  offers **Restart as admin**, which restarts the program with administrator rights and brings your
  windows back. Nothing is retried automatically — repeat the operation yourself afterwards.
- Anything else that fails is reported as a short message with the number of items and the first
  error. One failure never stops the rest.
- Cutting and copying carry over to Windows Explorer. Cut something there and paste it in KOTU and
  the files move rather than copy; KOTU marks its own cuts the same way, so Explorer reads them as
  a move too.

### The right-click menus

- **On a file** — Open in new instance · Cut · Copy · Rename · Delete · Uncheck all.
- **On a folder** — Cut · Copy · Paste · Rename · Delete · Uncheck all. Paste goes into that folder, not the one
  you are looking at.
- **On empty space** — New folder · Paste · Refresh · Uncheck all. Paste is greyed out when there is nothing to
  paste.

**Uncheck all** clears every check in the current folder, including checks hidden by a filter.
It preserves the selection highlight and scroll position, and updates the left list and centre
thumbnails together. It is disabled when there are no checks to clear.

Cut, Copy and Delete follow the same rule as dragging: the working set is the checked items in the
current view, or the selection if none are checked in view. If the item you right-clicked belongs
to that set, they act on the whole set; otherwise they act on that item alone.

### Keeping up with the folder

KOTU watches the folder it is showing. Files added, removed or renamed by other programs appear
within about half a second, without a Refresh. If the folder itself is deleted or unplugged, the
view moves up to the nearest folder that still exists.

### The Open file button

The button beside the menu in the bottom bar — tooltip **Open file** — is how you open a file
without leaving what you are looking at. It does not open the Windows file dialog. Instead the file
browser takes over the window: whichever panels were already open stay as they are, the missing
ones are added, and the centre becomes a thumbnail browser.

**It is a layer over what you were doing, and nothing underneath it can be reached while it is up.**
The bottom bar is covered and its buttons cannot be pressed, and the screen mode keys and the mode
button all do nothing — `Esc` and the back button take the layer off first, and only then carry on
down their usual order.

**It shows through.** The browser is drawn on a translucent ground, so the picture, the video or the
document you already had open stays visible behind it and you can tell that you are choosing a
replacement rather than starting from nothing. Thumbnails and file names themselves stay solid. In
places where panels were hidden, they come back **floating over** the content, and the content
keeps its full width. Panels that were already open stay as ordinary opaque sidebars. This follows
the panel arrangement in either windowed or full-screen state.

Press `Esc`, or the button again, to go back to exactly the arrangement you had. Choosing a file
also ends it. If the browser is already what you are looking at, the button flashes the centre view
instead of opening anything.

---

## 6. File associations and the Start menu

KOTU registers nothing until you ask. Everything happens under your own user account, so no
administrator rights are needed, and switching a toggle off removes the registration completely.

In **Settings → Explorer integration**:

- One switch at the top for the Explorer right-click entries: **Extract here with KOTU-archive** on
  archive files and **Compress with KOTU-archive** on everything. On Windows 11 both live under
  **Show more options** (`Shift+F10`).
- **Register all file associations** below it — one switch that turns every file type KOTU can
  claim on or off in one go. It reads as on only while every one of them is registered, and it
  leaves the right-click-menu switch alone.
- **Advanced options** under that — a link rather than a switch. Open it and the file types appear
  **one extension at a time**, grouped under the module that owns them: KOTU-image, KOTU-video,
  KOTU-audio, KOTU-document, KOTU-archive. Each extension has its own switch, so you can hand KOTU
  `.png` and leave `.gif` to something else. The master switch above drives every one of them.
  The list starts closed each time you open Settings.
- Under each module's heading, a line says how many of that module's extensions KOTU is currently
  the default app for, next to a **Set default...** button that opens the Windows "open with"
  dialog for a single extension you pick.

Turning an extension on also tries to make KOTU the default app for it. Windows protects a few
types and can refuse; when it does, the status line under the section says so and points you at
**Set default...**, which is the way through. Nothing opens the Windows default-apps page on its
own — with 48 extensions behind one master switch, that would mean dozens of pages at once.

If KOTU's own folder moves — after an update, or after you move a portable copy — the registrations
you turned on are repaired silently the next time it starts.

**The Start menu** is the button at the bottom-left corner (``Alt+` ``). It rises from the bar and
lists, from the bottom up: Min to tray, then All Readable, Document, Image, Video, Audio,
Archive, H/W Info, then Settings. There is no Exit entry here — closing the last window ends the
app, and the tray menu has **Exit KOTU**.

---

## 7. Several windows at once

KOTU runs as one program with as many windows as you like.

Ways to get a new one:

- `Shift+N` — a new, empty window of the module you are looking at;
- `Shift`+double-click a file in the built-in file browser;
- right-click a file there and choose **Open in new instance**.

Otherwise, opening a file re-uses an existing window of the same module.

Each window is independent: its own module, its own file, its own side panels, its own tray icon,
its own taskbar button, its own H/W Info selection. Every window carries its number at the front of
the title bar, so you can tell them apart in the taskbar and in `Alt`+`Tab`.

A new window inherits the size and position of the last window you closed.

**Minimising** a window works the standard Windows way — the window stays on the taskbar. To hide a
window completely, use the **Min to tray** entry at the bottom of the menu, or the same command in
the right-click menu of that window's tray icon (which spells it out as *Minimize to tray*). A
hidden window disappears from the taskbar and from `Alt`+`Tab`; its tray icon stays — click that
to bring it back.

---

## 8. Settings

The last entry in the menu at the bottom left. Each setting on that screen carries a one-line
description and a **Learn more** link; this is what those links point at. The screen reads, from the
top: **Display**, **Explorer integration**, **Playback**, **Troubleshooting**, **Updates**,
**About**, **Credits**, **Mission Statement**.

Settings is the one screen with no side panels — `F11`, `F12` and the edge buttons do nothing there,
and whatever was open slides away while you are on it.

### UI scale

Under **Display**. *System default* follows the Windows display scaling for this monitor, and the
list marks which entry that currently is. Picking a fixed value — 100% to 350% — overrides Windows
for KOTU only, and nothing else on the desktop changes.

A change takes effect in every open KOTU window immediately, including the Start menu and in-app
popup menus; there is nothing to restart. If the
Windows scaling on your monitor is a value the list does not offer, a note under the list says so.

This list is the only way to change the scale — there is no keyboard shortcut for it. `Ctrl`+`+` /
`Ctrl`+`-` and `Ctrl`+wheel belong to the content instead: in the Document module they zoom the
document ([2.4](#24-document--plain-text)), and `Ctrl`+wheel zooms an image or a PDF as it
always did.

### Interface design

**Changed in v0.436.0.** KOTU uses one interface with native Windows control states.
The design gallery is no longer shown under **Settings → Display**. Your previously saved
design choice is retained but is not applied. The common button and toolbar sizes and the
thin-control preference remain in place.

Light and dark appearance follow Windows. Document and media content keep their own
presentation; interface styling does not recreate open modules or documents.

### Explorer integration

The file-type switches and the right-click-menu switch, described in full in
[6](#6-file-associations-and-the-start-menu). In short:

- **Register all file associations** at the top flips every file type at once. It reads as on only
  while every one of them is registered, and it leaves the right-click-menu switch alone.
- **Advanced options** opens the list of individual extensions under it, grouped by module, each
  with its own switch. It starts closed.
- Everything is registered under **your own user account only**, so no administrator rights are
  needed, and turning a switch off removes the registration completely — nothing is left behind.
- Turning a switch on also tries to make KOTU the **default app** for that file type, so
  double-clicking one in Windows Explorer opens KOTU.
- Windows protects a few file types and can refuse that last step. When it does, the status line
  says so and you set that one type by hand with **Set default...**. The line under each module's
  heading says how many of its extensions KOTU is currently the default for.

### Playback

**Auto-play next file** decides what happens when a video or a track reaches its end. On — the
default — the next file in the same folder starts, which is how the folder plays as a list
([2.2](#22-video), [2.3](#23-audio)). Off, playback simply stops at the end of each file.

- It is one switch for both modules: Video and Audio share it.
- It only has a say while the loop button is off. With **Loop list** or **Repeat this file** set,
  that mode plays on and this switch is ignored — including the pass after a repeat count runs out,
  which still moves to the next file.
- Turning it off does not stop you moving on by hand: opening the next file works as always.

**Keep the display awake while a video plays** is the second switch, on by default. While it is on
and a video is actually playing, the screen saver stays away and the display does not time out;
pausing, stopping or closing the video releases that immediately. Audio playback is not affected.
Turning the switch while a video is playing takes effect at once.

### Troubleshooting

Three diagnostic switches, all off by default, that paint a small read-out over the window: **Shell
key diagnostics** (what the window keys are doing), **Editor decor diagnostics** (the text editor's
line measurements) and **Audio visualizer diagnostics** (how long a visualizer change takes). They
exist so that a bug report can carry a screenshot instead of a description; leave them off unless
you are chasing something. The settings file, below, closes the same section.

### The settings file

**Open settings.json** opens the settings file itself in a new KOTU window, so you can read or edit
it with the built-in text editor.

- It lives in `%AppData%\KOTU\settings.json`.
- Changes you make by hand apply after a restart — KOTU does not re-read the file while it runs.
- Editing it incorrectly can break your settings. Nothing validates what you type; a malformed file
  is the one way to lose your preferences.

### Updates

- **Current version**, **Latest version** and **Last checked** show the update status.
  **Next check in 23:59:59** counts down to the next check; a failed check is shown here too.
- KOTU checks once when the app starts, then 24 hours after the previous check finishes, even if
  Settings is closed. Failed checks use the same interval. Opening Settings does not start an
  extra check or change the schedule.
- A newer stable version with a larger middle version number shows an **Update available**
  prompt with **Yes** and **No**. For example, 0.438.0 → 0.439.0 prompts; 0.438.0 → 0.438.1 does not.
  The prompt waits while a welcome screen or another dialog is open, or all windows are minimized
  or in the tray. It does not bring a hidden window forward.
- **No** remembers that exact version and never asks about it again, even after restarting KOTU.
  A different qualifying version can still prompt. **Esc** only dismisses the current prompt;
  it does not save a refusal or immediately repeat the same prompt.
- **Yes** downloads the update and shows progress. In Settings, **Update to vX.Y.Z** starts the
  same download, including patch updates and versions you previously declined.
- When **Ready to install** appears, choose **Install and restart** to proceed, or **Later** to
  keep working. You can return to **Update to vX.Y.Z** when ready. KOTU asks about unsaved work in
  every open window before restarting. Cancelling that check keeps the windows and edits open;
  active jobs or another KOTU process can also postpone the restart.
- In-app updates are available in the official Setup.exe installation. The Standalone ZIP and
  KOTU Test do not receive these updates; install a newer matching build instead.

### About

**About** shows the version and a link to the repository. **Credits** follows with brief descriptions
of the external components used for PDF, HWP and other features. **Mission Statement** comes next.

The bottom bar of the Settings screen has a link to the project's Patreon page.

---

## 9. The three icons

A KOTU window is represented by three icons, and none of them is a plain logo. Each is drawn on the
spot and each says something different: the one in the **title bar** says which window this is, the
one in the **taskbar** says how big the open file is, and the one in the **notification area** says
what the module is doing right now.

They share one palette. Every module has a colour — Image green, Video red, Audio teal, Record orange,
Document purple, Archive amber, H/W Info blue, All Readable magenta — and that is the colour these icons use.

### 9.1 The title bar — 16 px

**The window number, and nothing else.** It is the same number the title bar spells out in front of
the name, so `3-KOTU - holiday.jpg` has a `3` in its icon. It does **not** change from module to
module or from file to file; only its colours move:

- **Nothing open** — the module's colour fills the tile, with the number in white.
- **A file open** — a dark tile with the number in the module's colour, lit up.

Settings, the unsupported-file notice and H/W Info sit outside that rule and use a dark tile with a
white number, since they have no open-or-closed state to show.

### 9.2 The taskbar and `Alt`+`Tab` — 32 px

**What is open and how big it is** — two lines, the file's extension over its size: `TXT` over
`40K`, `JPG` over `2.4M`. This one is the same in every module, because it is read from the file
rather than from the module.

With nothing open the tile is filled with the module's colour and carries its three letters — `IMG`,
`VID`, `AUD`, `REC`, `DOC`, `ARC`, `ALL`. H/W Info and the module-less screens instead show the KOTU icon
proper with a ring in the module's colour and a three-letter band under it.

Each window stands on its own in the taskbar rather than stacking into one group, so the numbers and
these tiles are how you tell them apart there and in `Alt`+`Tab`.

### 9.3 The notification area — 16 px

Every open window puts one small icon in the notification area and keeps it there for as long as the
window lives. **This is the one that differs per module**, and it keeps up with what you are doing.

- **Nothing open** — the module's colour fills the icon, with its three letters in white: `IMG`,
  `VID`, `AUD`, `REC`, `DOC`, `ARC` or `ALL`.
- **Something open** — a dark badge bordered in the module's colour, carrying that module's own two
  values in the same colour.

| Module | Idle | With something open |
|---|---|---|
| **Image** | `IMG` | the picture's **width** over its **height** in pixels — `4032` over `3024`. The two swap when what you are looking at is turned a quarter turn, whether by EXIF or by `R`. Five figures and up are shortened (`12k`) |
| **Video** | `VID` | the **resolution** (`1080p`) over the **average bit rate** (`4.2M`) — average over the whole file, not the moment |
| **Audio** | `AUD` | the **playing position** over **four small bars**. The bars move once a second while a track plays and sit low and still when it is paused or stopped. They are a sign of life, not a spectrum analysis |
| **Record** | `REC` | `REC` over the elapsed recording time while capture is active; it returns to the single idle label after saving or discarding |
| **Document** | `DOC` | the page you are on and the page count, split **diagonally** — current in the upper left, total in the lower right. PDFs count real pages; text and Markdown have none, so they read `1` and `1`. Four figures and up show as `999+` |
| **Archive** | `ARC` | the **kind** (`ZIP`, `7Z`) over the **compression ratio** (`0.42`). While a compress or extract job is running, the lower line becomes its **progress** (`45%`) instead |
| **All Readable** | `ALL` | whatever the module handling the file would show — open a photo and you get Image's two lines, open a video and you get Video's |
| **H/W Info** | `INF` | the two sensors selected in that window, one per line, **each in its own channel colour**. Select one and the second line is a dash; select none and it stays `INF` |
| Settings, the unsupported-file notice, an empty window | — | no values — the plain KOTU icon |

A line whose value cannot be read is drawn as a dash.

- The icon's tooltip is the window's title.
- **Left-click** brings that window to the front.
- **Right-click** opens a menu: **Activate window** · **Minimize to tray** · **Close this window** ·
  **Exit KOTU**. The last one closes every window.

---

*KOTU is free and open source, MIT-licensed. Source, releases and issue tracker:*
*https://github.com/zpstudios/kotu*
