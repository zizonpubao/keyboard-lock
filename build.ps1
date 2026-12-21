# 키보드 잠금 빌드 스크립트: 윈도우에 기본으로 들어 있는 .NET Framework 컴파일러(csc.exe)로 exe 를 만든다.
$ErrorActionPreference = 'Stop'
$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $csc)) { $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe' }
if (-not (Test-Path -LiteralPath $csc)) { throw '.NET Framework 4 컴파일러(csc.exe)를 찾지 못했어요.' }

if ($PSScriptRoot) { Set-Location -LiteralPath $PSScriptRoot }
& $csc /nologo /codepage:65001 /target:winexe /optimize+ /platform:anycpu `
    /out:KeyboardLock.exe `
    /r:System.Windows.Forms.dll /r:System.Drawing.dll `
    KeyboardLock.cs
if ($LASTEXITCODE -ne 0) { throw "빌드 실패 (exit $LASTEXITCODE)" }
Write-Host "빌드 완료: $(Join-Path $PSScriptRoot 'KeyboardLock.exe')"
