param([switch]$Preview)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$src = Join-Path $root 'src\RunBar.cs'
$manifest = Join-Path $root 'src\RunBar.manifest'
$icon = Join-Path $root 'assets\RunBar.ico'
$fw = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319'
$csc = Join-Path $fw 'csc.exe'
if (!(Test-Path -LiteralPath $csc)) { throw 'A Windows x64 .NET Framework installation is required.' }
$out = Join-Path $root 'dist\RunBar'
New-Item -Path $out,(Join-Path $out 'fonts') -ItemType Directory -Force | Out-Null
$refs = @('/reference:Microsoft.CSharp.dll','/reference:System.Windows.Forms.dll','/reference:System.Drawing.dll','/reference:System.Xaml.dll')
foreach ($name in @('WindowsBase.dll','PresentationCore.dll','PresentationFramework.dll')) {
    $refs += '/reference:' + (Join-Path $fw "WPF\$name")
}
$gui = Join-Path $out 'RunBar.exe'
$cli = Join-Path $out 'run.exe'
& $csc /nologo /optimize+ /platform:x64 /target:winexe /main:Gui "/out:$gui" "/win32manifest:$manifest" "/win32icon:$icon" @refs $src (Join-Path $root 'src\AppCatalog.cs')
if ($LASTEXITCODE) { throw 'GUI compilation failed.' }
& $csc /nologo /optimize+ /platform:x64 /target:exe /main:Cli "/out:$cli" @refs $src (Join-Path $root 'src\AppCatalog.cs')
if ($LASTEXITCODE) { throw 'CLI compilation failed.' }
foreach ($name in @('JetBrainsMono-Regular.ttf','OFL.txt')) {
    Copy-Item -LiteralPath (Join-Path $root "assets\fonts\$name") -Destination (Join-Path $out "fonts\$name") -Force
}
foreach ($name in @('LICENSE','README.md')) {
    Copy-Item -LiteralPath (Join-Path $root $name) -Destination (Join-Path $out $name) -Force
}
Copy-Item -LiteralPath $icon -Destination (Join-Path $out 'RunBar.ico') -Force
& $cli --self-test
if ($LASTEXITCODE) { throw 'Self-test failed.' }
& $cli --check shutdown
if ($LASTEXITCODE) { throw 'Shutdown dry run failed.' }
if ($Preview) {
    $target = Join-Path $root 'docs\runbar.png'
    $process = Start-Process -FilePath $gui -ArgumentList ('--render-preview "'+$target+'"') -PassThru -Wait -WindowStyle Hidden
    if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $target)) { throw 'Demo preview rendering failed.' }
}
Write-Output $out
