# Windows x64, Visual Studio Build Tools (managed desktop), .NET Framework 4.8 Developer Pack.
$ErrorActionPreference = 'Stop'
Set-Location $PSScriptRoot
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vs = & $vswhere -latest -products '*' -requires Microsoft.Component.MSBuild -property installationPath
if (!$vs) { throw 'Install Visual Studio Build Tools with .NET desktop build tools' }
$csc = Join-Path $vs 'MSBuild\Current\Bin\Roslyn\csc.exe'
$ref = Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8'
$src = "Application\Source"
$flags = @('/nologo','/optimize+','/deterministic+','/target:winexe','/platform:x64','/nostdlib+','/codepage:65001',"/win32icon:$src\guide.ico","/lib:$ref,Application",'/r:mscorlib.dll,System.dll,System.Core.dll,System.Drawing.dll,System.Windows.Forms.dll,System.Web.Extensions.dll,System.Net.Http.dll,System.IO.Compression.dll,Microsoft.Web.WebView2.Core.dll,Microsoft.Web.WebView2.WinForms.dll')
& $csc @flags '/out:GuideBook14.exe' "$src\Launcher.cs"
if ($LASTEXITCODE) { throw 'Launcher build failed' }
& $csc @flags '/out:Application\GuideBook14.Desktop.exe' "$src\Host.cs" "$src\Updates.cs"
if ($LASTEXITCODE) { throw 'Desktop build failed' }
$version = [Reflection.AssemblyName]::GetAssemblyName("$PSScriptRoot\Application\GuideBook14.Desktop.exe").Version.ToString(3)
if ($env:GITHUB_REF_TYPE -eq 'tag' -and "v$version" -ne $env:GITHUB_REF_NAME) { throw "Tag must be v$version" }
Write-Output "Built Guide Book 14 v$version"
