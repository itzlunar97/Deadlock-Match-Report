# Rebuilds assets\pack.zip (hero and item names and icons) and assets\app.ico.
# Run this after a Deadlock patch adds heroes or items, then run build.ps1.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Add-Type -AssemblyName System.Drawing, System.IO.Compression, System.IO.Compression.FileSystem, System.Net.Http
[Net.ServicePointManager]::SecurityProtocol = 'Tls12'
[Net.ServicePointManager]::DefaultConnectionLimit = 8
$assets = Join-Path (Split-Path $PSScriptRoot) 'assets'
$work = Join-Path ([IO.Path]::GetTempPath()) ("dmr-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force "$work\h", "$work\i", $assets | Out-Null
$http = New-Object Net.Http.HttpClient
$api = 'https://api.deadlock-api.com/v1/assets'

# Windows PowerShell's JSON reader has a size limit, so use the .NET one directly
Add-Type -AssemblyName System.Web.Extensions
$json = New-Object Web.Script.Serialization.JavaScriptSerializer
$json.MaxJsonLength = [int]::MaxValue
function Get-Json($url) { , $json.DeserializeObject([Text.Encoding]::UTF8.GetString($http.GetByteArrayAsync($url).Result)) }

$names = New-Object Collections.Generic.List[string]
$jobs = New-Object Collections.Generic.List[object]
foreach ($h in (Get-Json "$api/heroes")) {
    $names.Add("h`t$($h['id'])`t$($h['name'])")
    if ($h['player_selectable'] -and $h['images']['icon_image_small']) { $jobs.Add(@{ url = $h['images']['icon_image_small']; out = "$work\h\$($h['id']).png"; size = 128 }) }
}
foreach ($i in (Get-Json "$api/items")) {
    if ($i['type'] -ne 'upgrade') { continue }
    # items that cut enemy healing; Cheat Death only penalises its own buyer
    $p = $i['properties']; $anti = ''
    if ($p -and $p.ContainsKey('HealAmpReceivePenaltyPercent') -and $i['name'] -ne 'Cheat Death') {
        $v = 0.0; if ([double]::TryParse([string]$p['HealAmpReceivePenaltyPercent']['value'], [ref]$v) -and $v -ne 0) { $anti = 'antiheal' }
    }
    # stat lines for the build report: flat bonuses (innate) plus each section's headline numbers;
    # 'neg' marks the item's own drawbacks, such as Glass Cannon's max health loss
    $stats = New-Object Collections.Generic.List[string]; $seen = @{}
    foreach ($s in @($i['tooltip_sections'])) {
        if (-not $s) { continue }
        foreach ($a in @($s['section_attributes'])) {
            if (-not $a) { continue }
            $keys = @($a['elevated_properties']) + @($a['important_properties'])
            if ($s['section_type'] -eq 'innate') { $keys += @($a['properties']) }
            foreach ($k in $keys) {
                if (-not $k -or $seen[$k] -or -not $p -or -not $p.ContainsKey($k)) { continue }
                $q = $p[$k]; $v = [string]$q['value']; $l = [string]$q['label']
                $num = 0.0
                if (-not $l -or -not $v -or ([double]::TryParse($v, [ref]$num) -and $num -eq 0)) { continue }
                $seen[$k] = 1
                $neg = if ($q['negative_attribute'] -or ($num -lt 0 -and $l -notmatch 'Cooldown|Healing|Resist')) { '1' } else { '' }
                $stats.Add((($l, ($v + $q['postfix']).Trim(), $neg) -join '~').Replace('|', '/').Replace("`t", ' '))
            }
        }
    }
    $desc = ''
    if ($i['description'] -and $i['description']['desc']) {
        $desc = [regex]::Replace([string]$i['description']['desc'], '<[^>]+>', '')
        $desc = [regex]::Replace([Net.WebUtility]::HtmlDecode($desc), '\s+', ' ').Trim()
        if ($desc -match '\{') { $desc = '' }                 # unfilled template text
    }
    $act = if ($i['is_active_item']) { 'active' } else { '' }
    $names.Add((@('i', $i['id'], $i['name'], $i['item_slot_type'], $anti, $i['cost'], $i['item_tier'], $i['class_name'], $act, ($stats -join '|'), $desc, (@($i['component_items']) -join ',')) -join "`t"))
    $u = if ($i['shop_image']) { $i['shop_image'] } else { $i['image'] }
    if ($u) { $jobs.Add(@{ url = $u; out = "$work\i\$($i['id']).png"; size = 64 }) }
}
[IO.File]::WriteAllLines("$work\names.tsv", $names)

$failed = 0
foreach ($j in $jobs) { $j.task = $http.GetByteArrayAsync($j.url) }
foreach ($j in $jobs) {
    try {
        $src = [Drawing.Image]::FromStream((New-Object IO.MemoryStream(, $j.task.Result)))
        $dst = New-Object Drawing.Bitmap $j.size, $j.size
        $g = [Drawing.Graphics]::FromImage($dst)
        $g.InterpolationMode = 'HighQualityBicubic'; $g.PixelOffsetMode = 'HighQuality'
        $g.DrawImage($src, 0, 0, $j.size, $j.size); $g.Dispose(); $src.Dispose()
        $dst.Save($j.out, [Drawing.Imaging.ImageFormat]::Png); $dst.Dispose()
    } catch { $failed++ }
}
$zip = Join-Path $assets 'pack.zip'
if (Test-Path $zip) { Remove-Item $zip }
$z = [IO.Compression.ZipFile]::Open($zip, 'Create')
foreach ($f in Get-ChildItem $work -Recurse -File) {
    [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile($z, $f.FullName, $f.FullName.Substring($work.Length + 1).Replace('\', '/'))
}
$z.Dispose()
Remove-Item -Recurse -Force $work

# app icon: three bars on a dark tile
$pngs = foreach ($s in 256, 48, 32, 16) {
    $b = New-Object Drawing.Bitmap $s, $s
    $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'
    $u = $s / 16.0
    $path = New-Object Drawing.Drawing2D.GraphicsPath; $d = 5 * $u; $e = $s - $d - 0.5
    $path.AddArc(0, 0, $d, $d, 180, 90); $path.AddArc($e, 0, $d, $d, 270, 90); $path.AddArc($e, $e, $d, $d, 0, 90); $path.AddArc(0, $e, $d, $d, 90, 90); $path.CloseFigure()
    $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(25, 25, 25))), $path)
    $blue = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(51, 140, 237)); $orange = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(231, 102, 36))
    $g.FillRectangle($blue, [single](3 * $u), [single](8 * $u), [single](2.6 * $u), [single](5 * $u))
    $g.FillRectangle($blue, [single](6.7 * $u), [single](5.5 * $u), [single](2.6 * $u), [single](7.5 * $u))
    $g.FillRectangle($orange, [single](10.4 * $u), [single](3 * $u), [single](2.6 * $u), [single](10 * $u))
    $g.Dispose(); $m = New-Object IO.MemoryStream; $b.Save($m, [Drawing.Imaging.ImageFormat]::Png)
    @{ size = $s; data = $m.ToArray() }
}
$w = New-Object IO.BinaryWriter ([IO.File]::Create((Join-Path $assets 'app.ico')))
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$pngs.Count); $at = 6 + 16 * $pngs.Count
foreach ($p in $pngs) {
    $w.Write([byte]($p.size % 256)); $w.Write([byte]($p.size % 256)); $w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$p.data.Length); $w.Write([uint32]$at); $at += $p.data.Length
}
foreach ($p in $pngs) { $w.Write([byte[]]$p.data) }
$w.Close()
"pack.zip: $($jobs.Count - $failed) icons, $([math]::Round((Get-Item $zip).Length / 1KB)) KB" + $(if ($failed) { ", $failed icons failed" })
