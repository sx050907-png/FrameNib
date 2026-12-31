param([switch] $Test, [string] $OutDir = (Join-Path $PSScriptRoot 'build'))
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (!(Test-Path -LiteralPath $compiler)) { throw 'Requires .NET Framework 4.8 on Windows x64.' }
[void][System.IO.Directory]::CreateDirectory($OutDir)
$OutDir = (Resolve-Path -LiteralPath $OutDir).Path
$icon = Join-Path $OutDir 'FrameNib.ico'
$generator = Join-Path $OutDir 'IconBuilder.exe'
& $compiler /nologo /target:exe /platform:x64 "/out:$generator" /reference:System.Drawing.dll (Join-Path $PSScriptRoot 'src\Brand.cs') (Join-Path $PSScriptRoot 'assets\IconBuilder.cs')
if ($LASTEXITCODE -ne 0) { throw 'Could not compile icon generator' }
& $generator $icon
if ($LASTEXITCODE -ne 0) { throw 'Could not render icon' }

$flags = @('/nologo','/target:winexe','/platform:x64','/optimize+',"/win32icon:$icon",'/reference:System.Drawing.dll','/reference:System.Windows.Forms.dll')
$src = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'src') -File -Filter '*.cs' | Sort-Object Name | ForEach-Object FullName)
$exe = Join-Path $OutDir 'FrameNib.exe'
& $compiler @flags "/out:$exe" @src
if ($LASTEXITCODE -ne 0) { throw 'Application build failed' }
Write-Output $exe
if ($Test) {
    $testDir = Join-Path $OutDir ('tests-' + [Guid]::NewGuid().ToString('N').Substring(0,8))
    [void][System.IO.Directory]::CreateDirectory($testDir)
    $runner = Join-Path $testDir 'Tests.exe'
    $tests = @(Get-ChildItem -LiteralPath (Join-Path $PSScriptRoot 'tests') -File -Filter '*.cs' | Sort-Object Name | ForEach-Object FullName)
    & $compiler @flags "/out:$runner" '/define:TESTS' @src @tests
    if ($LASTEXITCODE -ne 0) { throw 'Test build failed' }
    $run = Start-Process -FilePath $runner -ArgumentList '--test' -WindowStyle Hidden -Wait -PassThru
    if ($run.ExitCode -ne 0) {
        Get-Content -LiteralPath (Join-Path $testDir 'fail.log')
        throw "Tests failed in $testDir"
    }
    $passed = Get-Content -LiteralPath (Join-Path $testDir 'pass.log')
    Write-Output "$($passed.Count) checks passed in $testDir"
}
