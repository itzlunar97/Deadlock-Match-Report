# Rebuilds assets\pack.zip (names and icons of heroes, items and abilities, and hero portraits) and assets\app.ico.
# Run this after a Deadlock patch adds or changes heroes, items or abilities, then run build.ps1.
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
Add-Type -AssemblyName System.Drawing, System.IO.Compression, System.IO.Compression.FileSystem, System.Net.Http
[Net.ServicePointManager]::SecurityProtocol = 'Tls12'
[Net.ServicePointManager]::DefaultConnectionLimit = 8
$assets = Join-Path (Split-Path $PSScriptRoot) 'assets'
$work = Join-Path ([IO.Path]::GetTempPath()) ("dmr-" + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Force "$work\h", "$work\i", "$work\a", "$work\p", $assets | Out-Null
$http = New-Object Net.Http.HttpClient
$api = 'https://api.deadlock-api.com/v1/assets'

# Windows PowerShell's JSON reader has a size limit, so use the .NET one directly
Add-Type -AssemblyName System.Web.Extensions
$json = New-Object Web.Script.Serialization.JavaScriptSerializer
$json.MaxJsonLength = [int]::MaxValue
function Get-Json($url) { , $json.DeserializeObject([Text.Encoding]::UTF8.GetString($http.GetByteArrayAsync($url).Result)) }

# A portrait is stored as two small JPEGs, color on black and transparency, at a fifth of the size of a PNG
Add-Type -ReferencedAssemblies System.Drawing -TypeDefinition @"
using System; using System.Drawing; using System.Drawing.Imaging; using System.Linq; using System.Runtime.InteropServices;
public static class Portrait {
    public static void Save(Image src, string path) {
        int w = src.Width, h = src.Height, n = w * h * 4; var px = new byte[n]; var a = new byte[n];
        using (var b = new Bitmap(w, h, PixelFormat.Format32bppPArgb)) {
            using (var g = Graphics.FromImage(b)) g.DrawImage(src, 0, 0, w, h);
            var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb); Marshal.Copy(d.Scan0, px, 0, n); b.UnlockBits(d);
        }
        for (int i = 0; i < n; i += 4) { a[i] = a[i + 1] = a[i + 2] = px[i + 3]; a[i + 3] = px[i + 3] = 255; }
        Write(px, w, h, path + ".jpg", 84); Write(a, w, h, path + "a.jpg", 80);
    }
    static void Write(byte[] px, int w, int h, string file, long q) {
        using (var b = new Bitmap(w, h, PixelFormat.Format32bppRgb)) {
            var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb); Marshal.Copy(px, 0, d.Scan0, px.Length); b.UnlockBits(d);
            var p = new EncoderParameters(1); p.Param[0] = new EncoderParameter(Encoder.Quality, q); b.Save(file, ImageCodecInfo.GetImageEncoders().First(c => c.MimeType == "image/jpeg"), p);
        }
    }
}
"@

# Numbers as people write them, not "+80.0" or "13.3333", and units once: some are in the list twice
function Get-Neat($t) {
    $t = [regex]::Replace([regex]::Replace($t, '(\d)\.0+(?!\d)', '$1'), '(\.\d)\d{2,}', '$1')
    [regex]::Replace([regex]::Replace($t, '(\d)(s|m|%)\2(?![a-z])', '$1$2'), '(\+1 (Ability )?Charge)s\b', '$1')
}
# A description as one plain line with $gap between its lines, or '' when a number in it was never filled in or it was never translated.
# Pictures of keys leave a hole in it: "Hold Ability 4 or [picture] to delay"
function Get-Plain($text, $gap) {
    $t = [regex]::Replace([string]$text, '(?s)<svg.*?</svg>', "`a")
    $t = [Net.WebUtility]::HtmlDecode([regex]::Replace([regex]::Replace($t, '<br\s*/?>|</?(p|li|ul)>', "`v"), '<[^>]+>', ''))
    $t = [regex]::Replace([regex]::Replace($t, '\s+(or|with)\s+\a(?=\s+to\b)', ''), '\a|\([\s\a]*\)', '')
    $t = [regex]::Replace([regex]::Replace($t, '([.,;:!?])\s*\v\s*', '$1 '), '\s*\v\s*', $gap)
    $t = Get-Neat ([regex]::Replace([regex]::Replace($t, '\s+', ' '), '\s+([.,;:!?)])', '$1'))
    $t = [regex]::Replace($t, '([.!?]):\s*', '$1 ')
    # a sentence that began with such a picture makes no sense without it: "[picture] to give health to friendly heroes."
    $t = [regex]::Replace([regex]::Replace($t, '([,.])(\s*,)+', '$1'), '(?<=[.!?] )[a-z][^.!?]*[.!?] ?', '').TrimStart(' ', ',', '.').TrimEnd(' ', ',')
    if ($t -match '\{' -or $t.StartsWith('#')) { '' } else { $t }
}
# What an upgrade changes, from its numbers, for the upgrades without a text of their own: "-20s Cooldown, +200 Max Health"
function Get-Bonus($a, $tier) {
    $say = New-Object Collections.Generic.List[string]
    if ($a['upgrades'] -and $a['upgrades'].Count -gt $tier) {
        foreach ($b in @($a['upgrades'][$tier]['property_upgrades'])) {
            if (-not $b -or $b['upgrade_type'] -or -not $a['properties'] -or -not $a['properties'].ContainsKey([string]$b['name'])) { continue }
            $q = $a['properties'][[string]$b['name']]; $v = [string]$b['bonus']; $l = [string]$q['label']; if (-not $l -or -not $v -or $l.StartsWith('#')) { continue }
            $unit = [string]$q['postfix']; if ($unit -and -not $v.EndsWith($unit) -and $v -match '\d$') { $v += $unit }
            if ($v -notmatch '^[-+]') { $v = '+' + $v }
            $say.Add("$v $l")
        }
    }
    Get-Neat ($say -join ', ')
}

# Texts for items the list has none for, see the top of event-items.tsv
$texts = @{}; $textsVersion = ''; $more = $null
foreach ($line in [IO.File]::ReadAllLines((Join-Path $PSScriptRoot 'event-items.tsv'))) {
    $c = $line.Split("`t"); if ($c.Length -lt 2 -or $line.StartsWith('#')) { continue }
    if ($c[0] -eq 'version') { $textsVersion = $c[1] }
    elseif ($c[0]) { $more = $texts[$c[0]] = @{ name = $c[1]; desc = $c[2]; stats = @{} } }
    else { $more.stats[$c[1]] = @{ prefix = $c[2]; postfix = $c[3]; label = $c[4]; whose = $(if ($c.Length -gt 5) { $c[5] } else { '' }) } }
}

$names = New-Object Collections.Generic.List[string]
$jobs = New-Object Collections.Generic.List[object]
$four = @{}; $codes = @{}                                      # whose ability a class name is and which of the four, and each hero's own code
foreach ($h in (Get-Json "$api/heroes")) {
    if ($h['player_selectable'] -and $h['items']) {
        foreach ($n in 1..4) { $c = [string]$h['items']["signature$n"]; if ($c) { $four[$c] = @($h['id'], $n) } }
        $codes[([string]$h['class_name']).Replace('hero_', '')] = $h['id']
    }
    $hue = if ($h['colors'] -and $h['colors']['style_hex']) { ([string]$h['colors']['style_hex']).TrimStart('#') } else { '' }
    $names.Add("h`t$($h['id'])`t$($h['name'])`t$hue")
    if ($h['player_selectable'] -and $h['images']['icon_image_small']) { $jobs.Add(@{ url = $h['images']['icon_image_small']; out = "$work\h\$($h['id']).png"; size = 128 }) }
    # portraits for the banners: c calm, w gloating (a win), l beaten (a loss)
    if ($h['player_selectable']) {
        foreach ($k in @(@('c', 'icon_hero_card'), @('w', 'hero_card_gloat'), @('l', 'hero_card_critical'))) {
            if ($h['images'][$k[1]]) { $jobs.Add(@{ url = $h['images'][$k[1]]; out = "$work\p\$($h['id'])$($k[0])"; size = 0 }) }
        }
    }
}
$list = New-Object Collections.Generic.List[object]; $listed = @{}
foreach ($i in (Get-Json "$api/items")) { $list.Add($i); $listed[[string]$i['class_name']] = 1 }
if ($texts.Keys | Where-Object { -not $listed[$_] }) {
    try { $older = Get-Json "$api/items?client_version=$textsVersion" }
    catch { $older = @(); Write-Warning "The item list of version $textsVersion can't be read, so matches from past events won't show all their items" }
    foreach ($i in $older) { $c = [string]$i['class_name']; if ($texts[$c] -and -not $listed[$c]) { $list.Add($i) } }
}
foreach ($i in $list) {
    if ($i['type'] -eq 'ability') {
        # the four of every hero, and moves a hero only has during the ultimate (slot 0), such as Silver's as a werewolf
        $class = [string]$i['class_name']; $of = $four[$class]
        if (-not $of -and $i['ability_type'] -eq 'signature' -and $i['start_trained'] -and $i['upgrades'] -and $i['name'] -ne $class) {
            foreach ($c in $codes.Keys) { if ($class.Contains("_$($c)_")) { $of = @($codes[$c], 0) } }
        }
        if (-not $of) { continue }
        $d = $i['description']; $text = ''; $tiers = @('', '', '')
        if ($d) { $text = Get-Plain $d['desc'] '. '; if (-not $text) { $text = (Get-Plain $d['passive'] '. ') + ' ' + (Get-Plain $d['active'] '. ') } }
        if (-not $text.Trim() -and $i['tooltip_details']) { $text = (@($i['tooltip_details']['info_sections']) | ForEach-Object { if ($_ -and $_['loc_string']) { Get-Plain $_['loc_string'] '. ' } }) -join ' ' }
        foreach ($n in 0..2) { if ($d) { $tiers[$n] = Get-Plain $d["t$($n + 1)_desc"] ', ' }; if (-not $tiers[$n]) { $tiers[$n] = Get-Bonus $i $n } }
        $names.Add((@('a', $i['id'], $i['name'], $class, $of[0], $of[1], $(if ($i['ability_type'] -eq 'ultimate') { 'ult' } else { '' }), $text.Trim()) + $tiers | ForEach-Object { ([string]$_).Replace("`t", ' ') }) -join "`t")
        if ($i['image']) { $jobs.Add(@{ url = $i['image']; out = "$work\a\$($i['id']).png"; size = 64 }) }
        continue
    }
    if ($i['type'] -ne 'upgrade') { continue }
    $more = $texts[[string]$i['class_name']]; if ($more -and $i['name'] -eq $i['class_name']) { $i['name'] = $more.name }
    # items that cut enemy healing; Cheat Death only penalises its own buyer
    $p = $i['properties']; $anti = ''
    if ($p -and $p.ContainsKey('HealAmpReceivePenaltyPercent') -and $i['name'] -ne 'Cheat Death') {
        $v = 0.0; if ([double]::TryParse([string]$p['HealAmpReceivePenaltyPercent']['value'], [ref]$v) -and $v -ne 0) { $anti = 'antiheal' }
    }
    # stat lines for the build report: flat bonuses (innate) plus each section's headline numbers, as label~amount~whose~amount in Street Brawl.
    # Whose is 1 for a drawback of the item's buyer, such as Glass Cannon's max health loss, and 2 for what it takes from enemies
    $stats = New-Object Collections.Generic.List[string]; $seen = @{}
    foreach ($s in @($i['tooltip_sections'])) {
        if (-not $s) { continue }
        foreach ($a in @($s['section_attributes'])) {
            if (-not $a) { continue }
            $keys = @($a['elevated_properties']) + @($a['important_properties'])
            if ($s['section_type'] -eq 'innate') { $keys += @($a['properties']) }
            foreach ($k in $keys) {
                if (-not $k -or $seen[$k] -or -not $p -or -not $p.ContainsKey($k)) { continue }
                $q = $p[$k]; $v = [string]$q['value']; $l = [string]$q['label']; $pre = [string]$q['prefix']; $post = [string]$q['postfix']
                $own = if (-not $l -and $more) { $more.stats[$k] }; if ($own) { $l = $own.label; $pre = $own.prefix; $post = $own.postfix }
                $num = 0.0
                if (-not $l -or -not $v -or ([double]::TryParse($v, [ref]$num) -and $num -eq 0)) { continue }
                $seen[$k] = 1
                # the sign is separate: a slow is listed as 24, with a minus in front of it
                $sign = if ($v.StartsWith('-')) { '' } elseif ($pre -eq '-') { '-' } elseif ($pre -eq '+' -or $pre -eq '{s:sign}') { '+' } else { '' }
                $less = ($sign + $v).StartsWith('-')
                $whose = if ($own) { $own.whose } elseif ($q['negative_attribute'] -or ($less -and $i['name'] -eq 'Cheat Death')) { '1' }
                    elseif ($less -and ($q['css_class'] -match 'slow|_down$' -or $q['provided_property_type'] -match 'SLOW|REDUCTION$|REDUCTION_PERCENT$|HEAL_AMP|DAMAGE_MULTIPLIER$|TECH_POWER$')) { '2' } else { '' }
                # "within Range" and the like; bonuses against NPCs say so already
                if ($q['conditional'] -and $l -notmatch 'NPC') { $l += ' ' + ([string]$q['conditional']).ToLower().Replace('after proc', 'once triggered') }
                $brawl = [string]$q['street_brawl_value']; if ($brawl) { $brawl = ($sign + $brawl + $post).Trim() }
                $stats.Add((($l, ($sign + $v + $post).Trim(), $whose, $brawl) -join '~').Replace('|', '/').Replace("`t", ' '))
            }
        }
    }
    $desc = ''
    if ($i['description'] -and $i['description']['desc']) {
        $desc = [regex]::Replace([string]$i['description']['desc'], '<[^>]+>', '')
        $desc = [regex]::Replace([Net.WebUtility]::HtmlDecode($desc), '\s+', ' ').Trim()
        if ($desc -match '\{') { $desc = '' }                 # unfilled template text
    }
    if (-not $desc -and $more) { $desc = $more.desc }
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
        if (-not $j.size) { [Portrait]::Save($src, $j.out); $src.Dispose(); continue }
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

# app icon: a crescent moon over three rising bars on a dark tile
$pngs = foreach ($s in 256, 48, 32, 16) {
    $b = New-Object Drawing.Bitmap $s, $s
    $g = [Drawing.Graphics]::FromImage($b); $g.SmoothingMode = 'AntiAlias'
    $u = $s / 16.0
    $path = New-Object Drawing.Drawing2D.GraphicsPath; $d = 5 * $u; $e = $s - $d - 0.5
    $path.AddArc(0, 0, $d, $d, 180, 90); $path.AddArc($e, 0, $d, $d, 270, 90); $path.AddArc($e, $e, $d, $d, 0, 90); $path.AddArc(0, $e, $d, $d, 90, 90); $path.CloseFigure()
    $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(18, 19, 23))), $path)
    $ivory = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(240, 234, 220)); $green = New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(95, 208, 143))
    $c1 = New-Object Drawing.Drawing2D.GraphicsPath; $c1.AddEllipse([single](2.6 * $u), [single](2.3 * $u), [single](5.8 * $u), [single](5.8 * $u))
    $c2 = New-Object Drawing.Drawing2D.GraphicsPath; $c2.AddEllipse([single](4.6 * $u), [single](1.5 * $u), [single](5.2 * $u), [single](5.2 * $u))
    # painted, not clipped, so the edges stay smooth
    $g.FillPath($ivory, $c1); $g.FillPath((New-Object Drawing.SolidBrush ([Drawing.Color]::FromArgb(18, 19, 23))), $c2)
    $k = 0; foreach ($top in 11.2, 9.4, 4.6) { $x = 3 + 3.7 * $k; $br = if ($k -eq 2) { $green } else { $ivory }; $g.FillRectangle($br, [single]($x * $u), [single]($top * $u), [single](2.6 * $u), [single]((13.4 - $top) * $u)); $k++ }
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
