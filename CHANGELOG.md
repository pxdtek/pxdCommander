# pxd Commander changelog

Internal log of what each version added. Not shown in the app yet.
Bump `<Version>` in `pxdCommander.csproj` for every release, and add an entry here.

## 1.4.10 (2026-12-17)
- "Show in folder" from a browser brings the open window to the front: the copy Windows starts passes its foreground
  right on (AllowSetForegroundWindow) and the open copy raises itself (MainWindow.BringToFront), also after selecting.
- Right-click › Compress video (one or more videos): High quality (H.265), Balanced (H.265), Small 720p (H.265) and For
  sharing 1080p (H.264). Each makes "name (compressed).mp4" beside the original, which is never changed. Runs in the
  jobs panel (progress, time left, cancel; undo removes the result) at below-normal priority, on the graphics card's
  encoder when there is one (NVENC, Quick Sync, AMF; the processor's encoder when the card refuses a video). A result
  that isn't smaller is thrown away. Uses an installed FFmpeg (not bundled); offers to install Gyan.FFmpeg.Essentials
  with winget otherwise (Core/Ffmpeg.cs, Ops/VideoEngine.cs).

## 1.4.9 (2026-12-04)
- The sidebar list under NETWORK switches between FREQUENT folders and RECENT FILES (the button beside the heading;
  remembered). Recent files is Windows' own list, so files opened in any app show up; it refreshes when the window
  comes back to the front. Click opens the file (images in the viewer), middle-click shows it selected in its folder,
  right-click has Show in folder, new tab or other pane, Remove from Recent and Properties. Files opened in Commander
  are added to Windows' recent list too (Core/RecentFiles.cs).

## 1.4.8 (2026-12-03)
- Clicking an image opens that image in the viewer. With Shuffle off it always showed the first image of the folder
  (a bug in pxd Image Viewer since 1.0.0, fixed there too).

## 1.4.7 (2026-11-30)
- Photos show the right way up in the preview pane and Quick Look: the orientation the camera or phone saved in the
  file (EXIF, all eight) is applied. The image viewer already did.

## 1.4.6 (2026-11-30)
- "Show in folder" from browsers and other apps selects the file and scrolls to it (several files too). Windows only
  passes the folder when it opens it; the file name comes afterwards through the shell's window list, which Commander
  now answers for 10 seconds after a folder is opened from outside (Core/ShellSelect.cs). If the folder is already the
  tab in front, that tab is used instead of opening another.
- Downloads sorts newest first, with folders and files mixed so the newest is on top. It keeps its own order: changing
  the sort there is remembered for Downloads only, and other folders keep the tab's sort.

## 1.4.5 (2026-11-17)
- Settings is a list of pages on the left (Files, Look, Behaviour, Windows, About) with the chosen page on the right,
  grouped under small headings, instead of one long list. It reopens on the page last looked at. About shows the
  version, "Check for updates", a "Check now" button and where your data is kept.
- Window opacity: Settings > Look > "Window opacity" (50–100 %) makes the main window and popped-out terminals
  see-through, live as the slider moves. The image viewer stays solid.

## 1.4.4 (2026-11-17)
- Default file manager: Settings > Behaviour > "Default file manager" (or the command palette's "Default file manager
  (on / off)") makes folders and drives opened from the desktop, shortcuts, Run, other apps and Win+E open in pxd
  Commander. Per user, no admin rights. The folder and drive defaults that were there before are saved and put back
  when it's switched off (or on uninstall); an update keeps it on. Explorer's own windows and the taskbar's File
  Explorer button still open Explorer.
- A drive passed by Windows ("C:\" arrives as `C:"`) opens the drive instead of failing.

## 1.4.3 (2026-11-13)
- Updates come from pxdtek.com: release info from pxdtek.com/gh/repos/pxdtek/pxdCommander/releases/latest, the setup
  and its checksum from pxdtek.com/dl/…. GitHub (now github.com/pxdtek/pxdCommander) is only the fallback when
  pxdtek.com fails, takes over 4 s or answers with a web page (a filter's block page), for the info, the setup and
  the checksum alike. A block page is never read, saved or run; the setup still has to match the release's SHA-256.

## 1.4.2 (2026-11-13)
- "Show folder sizes" switch where you look for it: at the top of each pane's ⋯ menu and on a right-click of the
  column titles. Ticking it in a network folder turns sizes on for all drives (network included); in a local folder,
  for local drives. Unticking turns them off and clears the sizes from every open tab. The ⋯ menu's "Folder sizes
  on…" submenu still picks No drives / Local drives / All drives, and the header menu has "Calculate folder sizes
  now" for a one-off count with the switch off. Every open tab follows any change, including from Settings.
- A server's share list (\\nas) gets folder sizes too with "All drives" on: each share is added up like any folder
  (it used to count as a list like This PC, so it never showed sizes). Switching sizes off mid-count no longer puts
  a finished number back afterwards.
- Folder sizes are remembered between runs (folder-sizes.tsv in the data folder, newest 20,000 folders). A folder
  counted before shows its last total the moment it appears, faded, while a fresh count runs quietly and replaces it
  (no "…" or shrinking numbers meanwhile). Totals younger than 5 minutes (30 on network drives) aren't recounted at
  all. A change inside a folder keeps its last total on screen until the recount ends; "Calculate folder sizes now"
  rechecks the subfolders too.

## 1.4.1 (2026-11-09)
- Updates install before the app opens, with no prompt: however it's started (Start menu, folder right-click, the
  Toolkit, a double-click), it first asks GitHub for the latest release (up to 4 s; offline or slow just opens it).
  If there's a newer one, the installed copy updates through the release's setup, quietly and in place (keeping the
  desktop shortcut and folder-menu choices), and a portable or Toolkit copy swaps its exe; then it opens with the
  same arguments. Not while another window is already open, not for setup/uninstall/--self-test/--write-icon, dev
  builds, PXD_NO_UPDATE=1 or with "Check for updates" off. The daily in-app prompt is gone; "Check for updates" in
  the menu still works on demand.

## 1.4.0 (2026-11-09)
- Renamed to pxd Commander (company: pxd, pxdtek.com). Exe pxdCommander.exe, settings in %APPDATA%\pxdCommander,
  installs to %LOCALAPPDATA%\Programs\pxd Commander, Start menu shortcut "pxd Commander", data override env var
  PXDCMD_DATA, repo github.com/pxdtek/pxdCommander, release assets pxdCommander-<v>-win-x64-setup.exe /
  -portable.zip and pxdcomm-setup.exe. New "pxd_" app icon.
- One-time migration from the earlier name, safe to repeat: the settings folder moves on first start; saved
  connection and Microsoft 365 passwords move in Credential Manager the first time they're used; installing (or a
  self-update) over an earlier install moves it from its old default folder, replaces its Apps entry, folder
  right-click entries and Start menu / desktop shortcuts (keeping the desktop and folder-menu choices) and removes
  the old exe.
- `--self-test <report.txt>` checks the migration and the installer without a window, against temp folders and a
  private registry hive.

## 1.3.10 (2026-11-08)
- Updating a portable copy, or one pxd Toolkit installed, now replaces that copy's pxdCommander.exe in place (the
  release's setup exe is the same single file) and reopens it, instead of opening the setup screen and leaving a
  second, installed copy behind. The old exe is kept as pxdCommander.exe.old until the next start and put back if
  the swap fails. pxd Toolkit 1.1.5 reads the updated exe's version, so it doesn't offer the same update again.

## 1.3.9 (2026-11-07)
- Built-in image viewer (pxd Image Viewer, also a standalone app at github.com/pxdtek/pxdImageViewer): opening
  an image shows it in its own window with deep, high-quality zoom (to 51,200%, crisp pixels and a pixel grid when far
  in), stepping through the tab's images in its sort order (several selected: just those), and slideshows with
  adjustable speed, shuffle, cross-fade and an option to keep the zoom between images. The tab selects whichever image
  is on screen. Right-click: Slideshow from here / Slideshow (folders); command palette: Slideshow of this folder.
  Settings > Behaviour > "Open images in the built-in viewer" switches back to Windows' default app. The viewer's
  preferences are shared with the standalone app (%APPDATA%\pxdImageViewer). Build needs pxdImageViewer cloned beside
  this repo.

## 1.3.8 (2026-11-05)
- Self-update: once a day, a few seconds after start-up, pxd Commander checks GitHub's latest release. If there's a
  newer version a card shows what's new with Update now / Later / Skip this version; nothing downloads until you
  click Update now. The installer is checked against the release's .sha256 file (a mismatch is thrown away), then
  an installed copy updates quietly in place, keeping your shortcut and folder-menu choices, and reopens. Portable
  copies open the normal setup screen. "Check for updates" is in the command palette and the ⋯ menu; Settings >
  Behaviour > "Check for updates" turns the daily check off. Copies before 1.3.8 can't update themselves.

## 1.3.7 (2026-11-05)
- Favorite hearts: a faint hollow heart sits left of each folder's icon. Click it to add the folder to favorites (it
  turns red and shows up in the sidebar); click a red heart to remove it. Folders that are already favorites show red
  wherever you browse. Settings > Look > "Favorite hearts" turns them off (on by default).

## 1.3.6 (2026-11-05)
- Mapped network drives get their own list/tiles button in the NETWORK header, separate from DRIVES, so each section
  can be rows or squares on its own. The choice is remembered.

## 1.3.5 (2026-11-05)
- Mapped network drives (the ones Windows/Explorer already has) are listed under NETWORK, below "Network", instead
  of among the local drives; DRIVES keeps local, USB and disc drives. Both follow the list/tile setting.

## 1.3.4 (2026-11-05)
- Slim scrollbars: a thin rounded thumb that stays the same width instead of widening over the list (and covering
  the Size column) when the pointer comes near. It brightens on hover or drag; clicking the track still pages.
  Colors follow the light and dark themes.

## 1.3.3 (2026-11-05)
- Multi-line commands in the terminal: pasted scripts keep their lines (the input grows to about ten lines, then
  scrolls), Shift+Enter starts another line, and Enter runs the whole thing as one piece. PowerShell gets it as a
  single script (loops and braces across lines work); over SSH the lines go to the shell as typed. The terminal
  shows the script's lines (PS> first, >> after). Up/Down move within a multi-line command instead of history.

## 1.3.2 (2026-11-05)
- Popped-out terminal windows are titled "pxd Terminal" (title bar and taskbar) instead of "pxd Commander".

## 1.3.1 (2026-11-05)
- Windows reopen where you left them: the main window and popped-out terminals remember their size, position and
  maximized state. It's saved as you move or resize (not only on a clean exit), and a position that's no longer on
  any screen (monitor unplugged) falls back to centred.
- Popped-out terminals use the app's own title bar: the pxd Commander mark, what the terminal is and its folder, and
  the same minimize / maximize / close buttons (drag empty space to move, double-click to maximize).

## 1.3.0 (2026-11-05)
- Pop-out terminal: the new button in the terminal header moves the same live session into its own window (a
  running command keeps going, history stays). Popped out, it is independent of the main window: browsing there
  neither moves it nor closes it, and its cd does not move the files. The button (or closing the window) docks it
  back into the tab; × in its header ends the session.
- App icon proportions match Explorer's folder: a little taller (100:88 instead of 93:73), so in the taskbar it's
  the same visual size as File Explorer's icon rather than looking short.

## 1.2.1 (2026-11-05)
- Bigger app icon: the Arctic folder now fills its frame edge to edge, like Explorer's own folder icon, so it is
  as large in the taskbar, Start menu and title bar.
- Add connection (the + beside CONNECTIONS) now says SSH outright: "SSH server (SFTP + terminal)…", "FTP / FTPS
  server…" and "Microsoft 365 PowerShell…". The connection type list reads "SSH (SFTP)".
- Map network drive moved into the NETWORK section's + menu; the sidebar list only shows Network itself.

## 1.2.0 (2026-11-02)
- Themes: Dark (the original), Light, or Match Windows (follows Windows' light/dark setting live). Switch in
  Settings ▸ Look, or with Ctrl+Alt+L / the "Light / dark theme" command. Everything recolors instantly: panes,
  lists, menus, tooltips, dialogs, previews, the terminal, and code colors (VS Code's light set in Light).
- New "Arctic" app icon: ice-white folder, blue rim and sheet, "pxd_" in bright-over-deep blue. The icon no
  longer follows the accent color.
- Terminal header: the Windows Terminal button is shorter and the title shortens itself in narrow panes, so nothing
  overlaps.

## 1.1.0 (2026-11-02)
- Terminal suggestions while typing: saved snippets first, then commands you've run before (most used and most
  recent first), then common admin commands for whatever you're connected to (Exchange Online, Graph, Teams,
  SharePoint, Security & Compliance, Azure, PowerShell, Linux). Arrow keys pick; Tab or Enter fills the line
  (it isn't run) and selects the first `<placeholder>`.
- Terminal **Commands** menu: browse the library by service, save the typed line as a snippet, remove snippets,
  clear remembered commands. Commands that look like they carry a password are never remembered.
- Full-size terminal: ⤢ in the terminal header or Ctrl+Shift+` gives it the whole tab, and the same again restores it.
- Auto-preview covers everything it can show: video, audio, PDF and Office documents, archives, and every kind of text
  (.txt, .log, .gitignore and other dot files, configs, code). Not folders, programs or unknown binaries.
- Colored previews for .gitignore, .gitattributes, .dockerignore, .npmrc, .gitmodules and similar dot files.
- Network: a NETWORK section in the sidebar. **Network** lists computers on the local network (same discovery as
  Explorer). Opening a computer lists its shared folders (admin shares hidden), with breadcrumbs Network › server ›
  share. Up goes share → computer → Network. You can type `network` or `\server`.
- Map network drive: pick a letter and a `\server\share`, choose whether to reconnect at sign-in, and optionally use
  a different account (optionally remembered in Windows Credential Manager). Mapped drives can be disconnected from
  the sidebar or This PC; shared folders get "Map network drive…" in their menu.
- Fix: non-English characters (ü, ✓, 日本) typed into the PowerShell terminal no longer get garbled.

## 1.0.0 (2026-11-02)
- Dual-pane file manager (side by side or stacked) with tabs, Details / Columns / Thumbnails views, natural sort,
  live folder watching, folder sizes, git status, labels, frecency (Frequent), favorites, batch rename, Quick Look,
  a command palette (Ctrl+K), and undo/redo for file operations.
- Background file-operation queue with conflict handling, Recycle Bin, and Windows shell context menus and icons.
- Mounted ISO/VHD detection and unmounting; drive list or compact drive tiles in the sidebar.
- Accent color picker (baby blue by default); custom title bar; the "pxd_" folder icon.
- FTP, FTPS and SFTP connections with saved logins in Windows Credential Manager, host key and certificate checks,
  and transfers between this PC and servers or between servers.
- Docked terminal per tab: SSH on servers, PowerShell on this PC. The terminal and the file view follow each
  other's folder. Windows commands work over SSH and Linux-style commands work in PowerShell.
- Microsoft 365 admin PowerShell connections (Exchange Online, Graph, Teams, SharePoint, Security & Compliance,
  Azure) with browser, device-code, certificate or saved-password sign-in, and a "Sign-in code" link button.
- Code previews colored by language with line numbers; minified JSON and XML are laid out. Auto-preview mode.
- Installer: pxdcomm-setup.exe (self-contained, per-user, no admin needed), with silent install and uninstall.
