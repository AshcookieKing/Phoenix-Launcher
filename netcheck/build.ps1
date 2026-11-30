param([string]$out = '')
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
if (-not $out) { $out = Join-Path $root 'PhoenixNetCheck.exe' }
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$sdk = (Get-ChildItem 'C:\Program Files\dotnet\sdk' -Directory | Sort-Object Name -Descending | Select-Object -First 1).FullName
$csc = Join-Path $sdk 'Roslyn\bincore\csc.dll'
$refs = 'mscorlib','System','System.Core','System.IO.Compression','System.Drawing','System.Windows.Forms','Microsoft.CSharp' | ForEach-Object { "-r:$fw\$_.dll" }
$archive = Join-Path $root 'zapret-discord-youtube-1.10.4.zip'
$hash = '291af673bd0238506f9548e0e94ca0abf244000f4c9a06960544fb01c5f97b34'
if (!(Test-Path -LiteralPath $archive)) {
    $tmp = "$archive.$([guid]::NewGuid()).download"
    try {
        Invoke-WebRequest 'https://github.com/Flowseal/zapret-discord-youtube/releases/download/1.10.4/zapret-discord-youtube-1.10.4.zip' -OutFile $tmp
        if ((Get-FileHash $tmp).Hash -ne $hash) { throw 'Unexpected Zapret archive SHA-256' }
        Move-Item -LiteralPath $tmp -Destination $archive
    } finally { if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp } }
}
if ((Get-FileHash $archive).Hash -ne $hash) { throw 'Unexpected Zapret archive SHA-256' }
& dotnet $csc -nologo -nostdlib -noconfig -target:winexe -optimize+ -langversion:7.3 `
  "-out:$out" "-win32manifest:$root\src\app.manifest" @refs "-resource:$archive,Phoenix.Zapret.zip" "-resource:$root\src\Zapret-LICENSE.txt,Phoenix.Zapret.License" "$root\src\NetCheck.cs" "$root\src\ZapretUpdates.cs"
if ($LASTEXITCODE -ne 0) { throw "build failed" }
Write-Host "OK -> $out"
