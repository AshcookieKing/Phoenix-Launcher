param([string]$out = '')
$ErrorActionPreference = 'Stop'
$root = $PSScriptRoot
if (-not $out) { $out = Join-Path $root 'PhoenixNetCheck.exe' }
$fw = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319'
$sdkRoot = 'C:\Program Files\dotnet\sdk'
$csc = if (Test-Path -LiteralPath $sdkRoot) {
    $sdk = (Get-ChildItem $sdkRoot -Directory | Sort-Object Name -Descending | Select-Object -First 1).FullName
    if ($sdk) { Join-Path $sdk 'Roslyn\bincore\csc.dll' }
}
$refs = 'mscorlib','System','System.Core','System.IO.Compression','System.Drawing','System.Windows.Forms','Microsoft.CSharp' | ForEach-Object { "-r:$fw\$_.dll" }
$archive = Join-Path $root 'zapret-discord-youtube-2.0.0.zip'
$hash = 'd684dd566ff286a4c4fc5615e06455058859f01e98142e2853468a9509ac3d70'
if (!(Test-Path -LiteralPath $archive)) {
    $tmp = "$archive.$([guid]::NewGuid()).download"
    try {
        Invoke-WebRequest 'https://github.com/Flowseal/zapret-discord-youtube/releases/download/2.0.0/zapret-discord-youtube-2.0.0.zip' -OutFile $tmp
        if ((Get-FileHash $tmp).Hash -ne $hash) { throw 'Unexpected Zapret archive SHA-256' }
        Move-Item -LiteralPath $tmp -Destination $archive
    } finally { if (Test-Path -LiteralPath $tmp) { Remove-Item -LiteralPath $tmp } }
}
if ((Get-FileHash $archive).Hash -ne $hash) { throw 'Unexpected Zapret archive SHA-256' }
$commonArgs = @('-nologo', '-nostdlib', '-noconfig', '-target:winexe', '-optimize+',
  "-out:$out", "-win32manifest:$root\src\app.manifest") + $refs + @(
  "-resource:$archive,Phoenix.Zapret.zip",
  "-resource:$root\src\Zapret-LICENSE.txt,Phoenix.Zapret.License",
  "$root\src\AssemblyInfo.cs", "$root\src\NetCheck.cs", "$root\src\ZapretUpdates.cs")
if ($csc -and (Test-Path -LiteralPath $csc)) {
    & dotnet $csc -langversion:7.3 @commonArgs
} else {
    & "$fw\csc.exe" @commonArgs
}
if ($LASTEXITCODE -ne 0) { throw "build failed" }
Write-Host "OK -> $out"
