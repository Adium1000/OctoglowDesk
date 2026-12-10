$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
[Console]::OutputEncoding = [Text.UTF8Encoding]::new($false)
Add-Type -AssemblyName System.Drawing
Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class MacroShellIcon {
 [StructLayout(LayoutKind.Sequential, CharSet=CharSet.Unicode)] public struct Info {
  public IntPtr Icon; public int Index; public uint Attributes;
  [MarshalAs(UnmanagedType.ByValTStr, SizeConst=260)] public string Display;
  [MarshalAs(UnmanagedType.ByValTStr, SizeConst=80)] public string Type;
 }
 [DllImport("shell32.dll", CharSet=CharSet.Unicode)] public static extern int SHParseDisplayName(string name, IntPtr context, out IntPtr pidl, uint mask, out uint attributes);
 [DllImport("shell32.dll", CharSet=CharSet.Unicode)] public static extern IntPtr SHGetFileInfo(IntPtr pidl, uint attributes, out Info info, uint size, uint flags);
 [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr icon);
}
'@
$shell = New-Object -ComObject Shell.Application
$folder = $shell.NameSpace('shell:AppsFolder')
if ($null -eq $folder) { throw 'AppsFolder is unavailable.' }
$result = @()
foreach ($item in $folder.Items()) {
 $target = [string]$item.Path
 $iconText = ''
 $pidl = [IntPtr]::Zero
 $info = New-Object MacroShellIcon+Info
 try {
  $attributes = [uint32]0
  $parsingName = if ([IO.Path]::IsPathRooted($target)) { $target } else { 'shell:AppsFolder\' + $target }
  if ([MacroShellIcon]::SHParseDisplayName($parsingName, [IntPtr]::Zero, [ref]$pidl, 0, [ref]$attributes) -eq 0) {
   $null = [MacroShellIcon]::SHGetFileInfo($pidl, 0, [ref]$info, [uint32][Runtime.InteropServices.Marshal]::SizeOf($info), 0x108)
   if ($info.Icon -ne [IntPtr]::Zero) {
    $icon = [Drawing.Icon]::FromHandle($info.Icon)
    $bitmap = $icon.ToBitmap()
    $stream = [IO.MemoryStream]::new()
    try { $bitmap.Save($stream, [Drawing.Imaging.ImageFormat]::Png); $iconText = [Convert]::ToBase64String($stream.ToArray()) }
    finally { $stream.Dispose(); $bitmap.Dispose(); $icon.Dispose() }
   }
  }
 } catch { } finally {
  if ($info.Icon -ne [IntPtr]::Zero) { $null = [MacroShellIcon]::DestroyIcon($info.Icon) }
  if ($pidl -ne [IntPtr]::Zero) { [Runtime.InteropServices.Marshal]::FreeCoTaskMem($pidl) }
 }
 $result += [pscustomobject]@{ Name=[string]$item.Name; Target=$target; Icon=$iconText }
 $null = [Runtime.InteropServices.Marshal]::FinalReleaseComObject($item)
}
$null = [Runtime.InteropServices.Marshal]::FinalReleaseComObject($folder)
$null = [Runtime.InteropServices.Marshal]::FinalReleaseComObject($shell)
ConvertTo-Json -InputObject @($result) -Compress -Depth 3
