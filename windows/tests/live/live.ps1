. "$PSScriptRoot/kit.ps1"
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type @'
using System; using System.Runtime.InteropServices; using System.Threading;
/// The wallpaper as Windows itself tells it, and what a user does in Settings. Written apart from the app.
public static class Desk {
  [StructLayout(LayoutKind.Sequential)] public struct R { public int Left, Top, Right, Bottom; }
  [ComImport, Guid("B92B56A9-8B55-4E14-9A89-0199BBB6F93B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface I {
    void SetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string m, [MarshalAs(UnmanagedType.LPWStr)] string f); [return: MarshalAs(UnmanagedType.LPWStr)] string GetWallpaper([MarshalAs(UnmanagedType.LPWStr)] string m);
    [return: MarshalAs(UnmanagedType.LPWStr)] string At(uint i); uint Count(); R Rect([MarshalAs(UnmanagedType.LPWStr)] string m); void SetColor(uint c); uint GetColor(); void SetPosition(int p); int GetPosition();
    void SetSlideshow([MarshalAs(UnmanagedType.IUnknown)] object a); [return: MarshalAs(UnmanagedType.IUnknown)] object GetSlideshow(); void SetOptions(int o, uint t); void GetOptions(out int o, out uint t); void Advance(IntPtr m, int d); int GetStatus(); }
  [ComImport, Guid("C2CF3110-460E-4fc1-B9D0-8A1C0C9CC4BD")] class C { }
  static I New() { return (I)new C(); }
  [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SystemParametersInfoW")] static extern bool Spi(uint a, uint b, string c, uint d);
  [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void SHParseDisplayName(string n, IntPtr c, out IntPtr l, uint a, out uint g);
  [DllImport("shell32.dll", PreserveSig = false)] static extern void SHCreateShellItemArrayFromIDLists(uint n, IntPtr[] l, [MarshalAs(UnmanagedType.IUnknown)] out object a);
  public static string Paper() { var w = New(); return w.Count() == 0 ? w.GetWallpaper(null) : w.GetWallpaper(w.At(0)); }
  public static uint Color() { return New().GetColor(); }
  public static int Fit() { return New().GetPosition(); }
  public static bool Sliding() { return (New().GetStatus() & 2) != 0; }
  public static uint SlideTime() { int o; uint t; New().GetOptions(out o, out t); return t; }
  public static void Choose(string f) { New().SetWallpaper(null, f); }
  public static void Set(uint color, int fit) { var w = New(); w.SetColor(color); w.SetPosition(fit); }
  public static void NoPicture() { Spi(0x14, 0, "", 3); }
  public static void Slides(string folder, uint t) { IntPtr l; uint g; object a; SHParseDisplayName(folder, IntPtr.Zero, out l, 0, out g); SHCreateShellItemArrayFromIDLists(1, new[] { l }, out a); var w = New(); w.SetSlideshow(a); w.SetOptions(0, t); }

  // Another app that waits for the message about palette.json.
  [StructLayout(LayoutKind.Sequential)] struct Msg { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public int x, y; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateWindowExW(uint e, string c, string n, uint s, int x, int y, int w, int h, IntPtr p, IntPtr m, IntPtr i, IntPtr z);
  [DllImport("user32.dll")] static extern bool DestroyWindow(IntPtr h);
  [DllImport("user32.dll")] static extern bool PeekMessageW(out Msg m, IntPtr h, uint a, uint b, uint r);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessageW(string s);
  static IntPtr ear;
  public static void Listen() { ear = CreateWindowExW(0, "Static", "ear", 0x80000000, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero); }
  public static bool Heard(string name, int seconds) { uint id = RegisterWindowMessageW(name); Msg m; bool yes = false; for (int i = 0; i < seconds * 20 && !yes; i++) { yes = PeekMessageW(out m, ear, id, id, 1); Thread.Sleep(50); } DestroyWindow(ear); return yes; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr SendMessageTimeoutW(IntPtr h, uint m, IntPtr w, string l, uint f, uint t, out IntPtr r);
  public static void ThemeChanged() { IntPtr r; SendMessageTimeoutW((IntPtr)0xffff, 0x1a, IntPtr.Zero, "ImmersiveColorSet", 2, 2000, out r); }
  [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, UIntPtr e);
  public static void RightClick(int x, int y) { SetCursorPos(x, y); Thread.Sleep(80); mouse_event(8, 0, 0, 0, UIntPtr.Zero); mouse_event(16, 0, 0, 0, UIntPtr.Zero); }
}
'@
$Pictures = "$Root\Tests\Screens\pictures"; $Mac = "$Root/windows/tests/Core.Tests/fixtures"
$Json = $Pictures.Replace('\', '\\')

# ---- what it looks like
Snapshot 'window-dark' "{`"appearance`":`"dark`",`"picture`":`"$Json\\Ember.png`",`"folder`":`"$Json`"}"
Snapshot 'window-light' "{`"appearance`":`"light`",`"picture`":`"$Json\\Lagoon.png`",`"folder`":`"$Json`",`"targets`":[`"alacritty`",`"terminal`"],`"colours`":[`"#8a4f7d`"]}"
[IO.File]::WriteAllText("$Out/broken.png", 'not a picture')
Snapshot 'window-unreadable' "{`"appearance`":`"dark`",`"picture`":`"$("$Out/broken.png".Replace('\', '/'))`",`"folder`":`"$Json`"}"

# ---- the same colours as on the Mac
function Far($a, $b) { $m = 0; foreach ($i in 1, 3, 5) { $m = [math]::Max($m, [math]::Abs([Convert]::ToInt32($a.Substring($i, 2), 16) - [Convert]::ToInt32($b.Substring($i, 2), 16))) }; return $m }
function Distance($a, $b) { $m = 0; foreach ($l in 'dark', 'light') { foreach ($k in 'background', 'surface', 'border', 'muted', 'subtext', 'text', 'accent', 'onAccent') { $m = [math]::Max($m, (Far $a.$l.$k $b.$l.$k)) }; foreach ($i in 0..15) { $m = [math]::Max($m, (Far $a.$l.ansi[$i] $b.$l.ansi[$i])) } }; return $m }
function Command { $i = [Diagnostics.ProcessStartInfo]::new($Exe); $args | ForEach-Object { $i.ArgumentList.Add($_) }; $i.RedirectStandardOutput = $true; $i.RedirectStandardError = $true; $q = [Diagnostics.Process]::Start($i); $o = $q.StandardOutput.ReadToEnd(); $e = $q.StandardError.ReadToEnd(); $q.WaitForExit(); return [pscustomobject]@{ Out = $o; Error = $e; Code = $q.ExitCode } }
foreach ($n in 'Ember', 'Lagoon', 'Moss') {
  $r = Command palette "$Pictures/$n.png"; $d = Distance ($r.Out | ConvertFrom-Json) (Get-Content -Raw "$Mac/mac-$($n.ToLower()).json" | ConvertFrom-Json)
  Check "the palette of $n is the Mac's, at most 4 of 255 apart: $d" ($r.Code -eq 0 -and $d -le 4)
}
$r = Command palette "$Out/broken.png"; Check 'a broken picture is an error' ($r.Code -eq 1 -and $r.Error -match 'Could not read broken.png') "$($r.Code) $($r.Error)"

# ---- on the real desktop, with the real folders of this user
$Data = "$env:APPDATA\Tavolozza"; $Shell = New-Object -ComObject Shell.Application
$mine = [IO.Path]::GetFullPath("$Out\mine.png"); $b = New-Object System.Drawing.Bitmap 800, 500; $g = [System.Drawing.Graphics]::FromImage($b); $g.Clear([System.Drawing.Color]::FromArgb(40, 90, 160)); $g.FillRectangle([System.Drawing.Brushes]::Orange, 0, 0, 200, 500); $g.Dispose(); $b.Save($mine); $b.Dispose()
[Desk]::Set(0x305070, 3); [Desk]::Choose($mine); Start-Sleep 2 # Fit, with borders in the colour 70 50 30
$terminal = "$env:LOCALAPPDATA\Packages\Microsoft.WindowsTerminal_8wekyb3d8bbwe\LocalState\settings.json"; New-Item -ItemType Directory -Force (Split-Path $terminal) | Out-Null
$settings = "// My settings`r`n{`r`n    `"profiles`":`r`n    {`r`n        `"defaults`": { `"colorScheme`": `"Campbell`", `"opacity`": 90 }, // for all`r`n        `"list`": [ { `"name`": `"PowerShell`" }, ]`r`n    },`r`n    /* mine */`r`n    `"schemes`": [],`r`n}`r`n"
[IO.File]::WriteAllText($terminal, $settings)
# This machine has a real Windows Terminal open. It adds its own profiles to a file that has none and writes it again: comments go into what it made of it.
Start-Sleep 5; $real = [IO.File]::ReadAllText($terminal); if ($real -ne $settings) { $settings = $real.Replace('"profiles":', "/* mine */`r`n    `"profiles`": // for all").Replace("`"opacity`": 90", '"opacity": 100 /* solid */').Insert(0, "// My settings`r`n"); [IO.File]::WriteAllText($terminal, $settings); Start-Sleep 5 }
Check 'the sample settings stay as they are' ([IO.File]::ReadAllText($terminal) -ceq $settings); [IO.File]::WriteAllText("$Out/terminal-before.json", $settings); $notes = [regex]::Matches($settings, '//[^\r\n"]*|/\*.*?\*/').Value | Where-Object { $_ -match 'My settings|for all|mine|solid' }
$loose = "$env:LOCALAPPDATA\Microsoft\Windows Terminal\settings.json"; New-Item -ItemType Directory -Force (Split-Path $loose) | Out-Null; [IO.File]::WriteAllText($loose, '{}')
New-Item -ItemType Directory -Force "$env:APPDATA\warp\Warp\data\themes" | Out-Null; [IO.File]::WriteAllText("$env:APPDATA\warp\Warp\data\themes\tavolozza.yaml", 'someone else')

New-Item -ItemType Directory -Force $Data | Out-Null; [IO.File]::WriteAllText("$Data\state.json", "{`"folder`":`"$Json`",`"appearance`":`"dark`"}")
$app = Start-Process $Exe -PassThru; $script:Started += $app
$A = [System.Windows.Automation.AutomationElement]; $Tree = [System.Windows.Automation.TreeScope]
function Window { [Win]::Of($app.Id) | Where-Object { [Win]::Title($_) -eq 'Tavolozza' -and [Win]::OnScreen($_, 400) } | Select-Object -First 1 }
function Named($name) { $w = Window; if ($w) { $A::FromHandle($w).FindFirst($Tree::Descendants, [System.Windows.Automation.PropertyCondition]::new($A::NameProperty, $name)) } }
function Spot($name) { $e = Named $name; if (-not $e) { Picture "missing" | Out-Null; Copy-Item "$Data\log.txt" "$Out/real-log.txt"; throw "nothing called '$name' in the window" }; $r = $e.Current.BoundingRectangle; return [int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2) }
function Open { $q = Start-Process $Exe -PassThru; $q.WaitForExit(15000) | Out-Null; $h = $null; Until 10 { [bool](Window) } | Out-Null; Start-Sleep -Milliseconds 700 }
function Press($name) { Front (Window); $x, $y = Spot $name; [Win]::Click($x, $y); Start-Sleep -Milliseconds 900 }
function Palette { Get-Content -Raw "$Data\palette.json" | ConvertFrom-Json }
function WaitPalette($name) { Until 12 { try { (Palette).name -eq $name } catch { $false } } | Out-Null; Start-Sleep 1 }
# On this machine Windows itself can show a message about its paging file, and then a window to change it.
function CloseNotices { foreach ($i in 1..4) { $h = [Win]::Of(0) | Where-Object { [Win]::Title($_) -in 'System Properties', 'Performance Options' } | Select-Object -First 1; if (-not $h) { return }; Front $h; [Win]::Keys(0x1B); Start-Sleep 2 } }
function Bare($name) { CloseNotices; $Shell.MinimizeAll(); Start-Sleep 2; [Win]::SetCursorPos(1000, 500) | Out-Null; $p = Picture $name; return $p }
function Same($p, $x, $y, $r, $g, $b, $slack = 8) { $c = $p.GetPixel($x, $y); return [math]::Abs($c.R - $r) -le $slack -and [math]::Abs($c.G - $g) -le $slack -and [math]::Abs($c.B - $b) -le $slack }
# The picture fitted to the width of the screen, compared at points away from the icons and from the taskbar.
function Fitted($p, $file) {
  $s = [System.Drawing.Bitmap]::new($file); $k = [math]::Min($p.Width / $s.Width, $p.Height / $s.Height); $top = ($p.Height - $s.Height * $k) / 2; $side = ($p.Width - $s.Width * $k) / 2; $good = 0; $all = 0
  foreach ($x in 300, 450, 600, 750, 900) { foreach ($y in 120, 220, 320, 420, 520, 620) { $c = $s.GetPixel([int](($x - $side) / $k), [int](($y - $top) / $k)); $all++; if (Same $p $x $y $c.R $c.G $c.B 14) { $good++ } } }; $s.Dispose(); return "$good of $all"
}
function Enough($t) { $a, $b = $t -split ' of '; return [int]$a -ge [int]$b - 3 } # a point can fall on an edge

Check 'the first start shows the window' (Until 25 { [bool](Window) }); Start-Sleep 3
Picture 'first-start' | Out-Null; Check 'it starts from the wallpaper in use' ((Palette).name -eq 'mine') (Palette).name
$p = Bare 'desktop-before'; Check 'the test sees the wallpaper of before' (Enough (Fitted $p $mine)) (Fitted $p $mine)

Open; [Desk]::Listen(); $x, $y = Spot 'Wallpaper Lagoon'; [Win]::Click($x, $y)
Check 'other apps hear about the new palette' ([Desk]::Heard('app.tavolozza.palette', 20)); WaitPalette 'Lagoon'; Picture 'chosen-lagoon' | Out-Null
Check 'a click sets the wallpaper' ([Desk]::Paper() -eq "$Pictures\Lagoon.png") ([Desk]::Paper())
Check 'the fit and the background colour stay' ([Desk]::Fit() -eq 3 -and [Desk]::Color() -eq 0x305070) "$([Desk]::Fit()) $([Desk]::Color())"
$t = Palette; $d = Distance $t (Get-Content -Raw "$Mac/mac-lagoon.json" | ConvertFrom-Json); Check "palette.json follows, $d of 255 from the Mac's" ($t.name -eq 'Lagoon' -and $t.version -eq 1 -and $d -le 4) $t.name
$p = Bare 'desktop-lagoon'; $f = Fitted $p "$Pictures\Lagoon.png"; Check "the picture is on the desktop: $f points" (Enough $f); Check 'and the border has the old colour' (Same $p 600 25 0x70 0x50 0x30) $p.GetPixel(600, 25)

Open; foreach ($n in 'Windows Terminal', 'WezTerm', 'Alacritty', 'Warp', 'fzf in PowerShell') { Press $n }; Start-Sleep 1; Picture 'programs-on' | Out-Null
Press 'Copy settings'; Check 'the settings for VS Code are on the clipboard' ((Get-Clipboard -Raw) -match '^"workbench.colorCustomizations": \{' -and (Get-Clipboard -Raw).Contains((Palette).dark.accent))
$run = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Run'; Press 'Open when I sign in'; $v = (Get-ItemProperty $run -ErrorAction Ignore).Tavolozza; Press 'Open when I sign in'; Check 'opens when I sign in, and no longer' ($v -and $v.Trim('"') -eq (Get-Item $Exe).FullName -and -not (Get-ItemProperty $run -ErrorAction Ignore).Tavolozza) $v
$t = Palette; $now = Get-Content -Raw $terminal; $j = $now | ConvertFrom-Json
Check 'Windows Terminal: the scheme is there and chosen' ($j.profiles.defaults.colorScheme -eq 'Tavolozza' -and $j.schemes[0].name -eq 'Tavolozza' -and $j.schemes[0].background -eq $t.dark.background -and $j.schemes[0].brightWhite -eq $t.dark.ansi[15] -and $j.profiles.defaults.opacity -ge 90) $now
Check 'Windows Terminal: comments stay' (@($notes).Count -ge 3 -and -not ($notes | Where-Object { -not $now.Contains($_) }) -and $now.StartsWith('// My settings')) $now
$wt = [Win]::Of(0) | Where-Object { [Win]::Class($_) -eq 'CASCADIA_HOSTING_WINDOW_CLASS' } | Select-Object -First 1
if ($wt) {
  [Win]::ShowWindow($wt, 9) | Out-Null; Front $wt; Start-Sleep 2; $p = Picture 'terminal'; $q = New-Object Win+Rect; [Win]::GetWindowRect($wt, [ref]$q) | Out-Null; $hit = 0; $all = 0; $c = [System.Drawing.ColorTranslator]::FromHtml($t.dark.background)
  for ($x = [math]::Max(0, $q.Left) + 40; $x -lt [math]::Min(1024, $q.Right) - 40; $x += 9) { for ($y = $q.Top + 80; $y -lt [math]::Min(700, $q.Bottom) - 40; $y += 7) { $all++; if (Same $p $x $y $c.R $c.G $c.B 3) { $hit++ } } }
  Check "a real Windows Terminal takes the background at once: $hit of $all points" ($hit -gt $all * 0.5); [Win]::ShowWindow($wt, 6) | Out-Null; Open
} else { '  --    no Windows Terminal window here' }
Copy-Item $terminal "$Out/terminal-settings.json"
Check 'Windows Terminal without the Store too' ((Get-Content -Raw $loose | ConvertFrom-Json).profiles.defaults.colorScheme -eq 'Tavolozza')
$files = @{ WezTerm = "$HOME\.config\wezterm\colors\tavolozza.toml"; Alacritty = "$env:APPDATA\alacritty\tavolozza.toml"; fzf = "$HOME\.config\tavolozza\fzf.ps1" }
foreach ($k in $files.Keys) { Check "$k has its file" ((Test-Path $files[$k]) -and (Get-Content -Raw $files[$k]).Contains($t.dark.accent)) }
$env:FZF_DEFAULT_OPTS = '--height 40%'; . $files.fzf; Check 'the file for fzf runs in PowerShell' ($env:FZF_DEFAULT_OPTS -match "^--height 40% --color=fg:$($t.dark.text),") $env:FZF_DEFAULT_OPTS
Check "a file that is someone else's is left alone, and said" ((Get-Content -Raw "$env:APPDATA\warp\Warp\data\themes\tavolozza.yaml") -eq 'someone else' -and (Select-String -Path "$Data\log.txt" -Pattern "warp: .*left alone" -Quiet))

Press 'Light'; Check 'light colours on demand' ((Get-Content -Raw $files.Alacritty).Contains($t.light.background) -and (Get-Content -Raw $terminal).Contains($t.light.background)); Picture 'light' | Out-Null
$k = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize'; New-Item -Force -ErrorAction Ignore $k | Out-Null; Press 'System'
foreach ($v in 0, 1) { Set-ItemProperty $k AppsUseLightTheme $v -Type DWord; [Desk]::ThemeChanged(); $want = $v ? $t.light.background : $t.dark.background; Check "follows Windows to $($v ? 'light' : 'dark')" (Until 6 { (Get-Content -Raw $files.Alacritty).Contains($want) }) }
Press 'Dark'

Press 'Plain colour #b0432e'; WaitPalette '#b0432e'; Check 'a plain colour has its theme' ((Palette).name -eq '#b0432e') (Palette).name; Check 'the programs follow' ((Get-Content -Raw $terminal).Contains((Palette).dark.background))
Picture 'chosen-plain' | Out-Null; $p = Bare 'desktop-plain'; Check 'the whole desktop has the colour' ((Same $p 600 25 0xb0 0x43 0x2e 3) -and (Same $p 600 400 0xb0 0x43 0x2e 3) -and (Same $p 900 650 0xb0 0x43 0x2e 3)) "$($p.GetPixel(600, 25)) $($p.GetPixel(600, 400))"

Open; Press 'Put my wallpaper back'; Start-Sleep 5
Check 'undo: the picture, the colour and the fit of before' ([Desk]::Paper() -eq $mine -and [Desk]::Color() -eq 0x305070 -and [Desk]::Fit() -eq 3) "$([Desk]::Paper()) $([Desk]::Color())"
Check 'undo: the colours follow' ((Palette).name -eq 'mine'); Check 'undo: the button is gone' (-not (Named 'Put my wallpaper back'))
$p = Bare 'desktop-undone'; Check 'undo: it is on the desktop' ((Enough (Fitted $p $mine)) -and (Same $p 600 25 0x70 0x50 0x30)) (Fitted $p $mine)

# The user changes it in Settings, which has nothing to do with Tavolozza.
[Desk]::Choose("$Pictures\Ember.png"); Check 'follows a change made elsewhere' (Until 20 { (Palette).name -eq 'Ember' }) (Palette).name
$r = Command set '#173b3f'; Check 'the command sets a plain colour, and the open app follows' ($r.Code -eq 0 -and (Until 10 { (Palette).name -eq '#173b3f' })) "$($r.Out) $($r.Error)"
Remove-Item $mine; Open; Press 'Put my wallpaper back'; Start-Sleep 5; Check 'undo goes back to the last own choice' ([Desk]::Paper() -eq "$Pictures\Ember.png") ([Desk]::Paper())

Front (Window); $x, $y = Spot 'Wallpaper Moss'; [Desk]::RightClick($x, $y); Start-Sleep 1; Picture 'menu' | Out-Null
$item = $A::RootElement.FindFirst($Tree::Descendants, [System.Windows.Automation.PropertyCondition]::new($A::NameProperty, 'Take only the colours')); if ($item) { $q = $item.Current.BoundingRectangle; [Win]::Click([int]($q.X + 30), [int]($q.Y + $q.Height / 2)) }; Start-Sleep 2; Picture 'only-colours' | Out-Null
Check 'only the colours: the theme changes, the desktop does not' ((Palette).name -eq 'Moss' -and [Desk]::Paper() -eq "$Pictures\Ember.png") "$((Palette).name) $([Desk]::Paper())"
Press 'Follow the wallpaper'; Check 'and back to the wallpaper' ((Palette).name -eq 'Ember') (Palette).name

# A plain background and a slide show of Windows itself come back too.
[Desk]::Set(0x604020, 3); [Desk]::NoPicture(); Check "reads the plain background of Windows" (Until 20 { (Palette).name -eq '#204060' }) (Palette).name
Press 'Wallpaper Lagoon'; WaitPalette 'Lagoon'; $set = [Desk]::Paper(); Press 'Put my wallpaper back'; Start-Sleep 5; Check 'undo: a plain background' ($set -eq "$Pictures\Lagoon.png" -and -not [Desk]::Paper() -and [Desk]::Color() -eq 0x604020) "$set, then '$([Desk]::Paper())' $([Desk]::Color())"
$p = Bare 'desktop-solid'; Check 'undo: it is on the desktop' (Same $p 600 400 0x20 0x40 0x60 3) $p.GetPixel(600, 400)
[Desk]::Slides($Pictures, 1800000); Start-Sleep 4; if ([Desk]::Sliding()) {
  Open; Press 'Plain colour #1b2748'; WaitPalette '#1b2748'; $stopped = -not [Desk]::Sliding(); $n = (Palette).name; Start-Sleep 3; Press 'Put my wallpaper back'; Start-Sleep 4
  Check 'undo: a slide show' ($stopped -and $n -eq '#1b2748' -and [Desk]::Sliding() -and [Desk]::SlideTime() -eq 1800000) "stopped $stopped, $n, runs again $([Desk]::Sliding()) every $([Desk]::SlideTime()), $([Desk]::Paper())"
} else { '  --    this Windows runs no slide show, so its undo was not tried' }

Open; foreach ($n in 'Windows Terminal', 'WezTerm', 'Alacritty', 'Warp', 'fzf in PowerShell') { Press $n }; Start-Sleep 1
Check 'switched off, Windows Terminal has its old file, byte by byte' ([IO.File]::ReadAllText($terminal) -ceq $settings -and [IO.File]::ReadAllText($loose) -ceq '{}') ([IO.File]::ReadAllText($terminal))
Check 'and the files are gone' (-not ($files.Values | Where-Object { Test-Path $_ }) -and (Test-Path "$env:APPDATA\warp\Warp\data\themes\tavolozza.yaml"))
$Shell.MinimizeAll(); Start-Sleep 3; $app.Refresh(); $c = $app.TotalProcessorTime.TotalSeconds; Start-Sleep 20; $app.Refresh(); $c = $app.TotalProcessorTime.TotalSeconds - $c; Check "at rest it uses no processor to speak of: $([math]::Round($c / 0.2, 2))%" ($c -lt 0.3)
StopApp $app; Copy-Item "$Data\log.txt" "$Out/real-log.txt"

$app2 = StartApp 'tray' "{`"picture`":`"$Json\\Moss.png`"}" @{ TAVOLOZZA_SHOW = '1' }; Start-Sleep 4; TrayPicture $app2 'tray'; $before = [Desk]::Paper(); StopApp $app2
Check 'a copy for tests writes only in its own folder' ((Test-Path "$($app2.Data)/palette.json") -and [Desk]::Paper() -eq $before)
LikeAPerson
Finish
