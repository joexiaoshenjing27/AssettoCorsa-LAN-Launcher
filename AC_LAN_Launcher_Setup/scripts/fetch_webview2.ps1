$ErrorActionPreference = "Stop"

$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$SetupRoot = Split-Path -Parent $ScriptDir
$OutDir = Join-Path $SetupRoot "vendor\webview2"

$CoreDll = Join-Path $OutDir "Microsoft.Web.WebView2.Core.dll"
$WinFormsDll = Join-Path $OutDir "Microsoft.Web.WebView2.WinForms.dll"
$LoaderDll = Join-Path $OutDir "WebView2Loader.dll"

if ((Test-Path $CoreDll) -and (Test-Path $WinFormsDll) -and (Test-Path $LoaderDll)) {
    $s1 = (Get-Item $CoreDll).Length
    $s2 = (Get-Item $WinFormsDll).Length
    $s3 = (Get-Item $LoaderDll).Length
    if ($s1 -gt 1024 -and $s2 -gt 1024 -and $s3 -gt 1024) {
        Write-Host "[WebView2] Cached DLLs already present in $OutDir"
        exit 0
    }
}

New-Item -ItemType Directory -Force -Path $OutDir | Out-Null

$Version = "1.0.2903.40"
$Url = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$Version/microsoft.web.webview2.$Version.nupkg"
$TempDir = Join-Path $env:TEMP ("wv2_nuget_" + [Guid]::NewGuid().ToString("N"))
$NupkgPath = Join-Path $TempDir "webview2.zip"
$ExtractDir = Join-Path $TempDir "extracted"

try {
    New-Item -ItemType Directory -Force -Path $TempDir | Out-Null
    Write-Host "[WebView2] Downloading Microsoft.Web.WebView2 $Version from NuGet..."
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    Invoke-WebRequest -Uri $Url -OutFile $NupkgPath -UseBasicParsing

    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory($NupkgPath, $ExtractDir)

    $LibCandidates = @("lib\net45", "lib\net462", "lib\net461")
    $FoundLib = $null
    foreach ($c in $LibCandidates) {
        $p = Join-Path $ExtractDir $c
        if ((Test-Path (Join-Path $p "Microsoft.Web.WebView2.Core.dll")) -and (Test-Path (Join-Path $p "Microsoft.Web.WebView2.WinForms.dll"))) {
            $FoundLib = $p
            break
        }
    }

    if (-not $FoundLib) {
        throw "Could not find net45/net462 WebView2 managed assemblies inside NuGet package."
    }

    $NativeLoader = Join-Path $ExtractDir "runtimes\win-x64\native\WebView2Loader.dll"
    if (-not (Test-Path $NativeLoader)) {
        throw "Could not find runtimes\win-x64\native\WebView2Loader.dll inside NuGet package."
    }

    Copy-Item -Path (Join-Path $FoundLib "Microsoft.Web.WebView2.Core.dll") -Destination $CoreDll -Force
    Copy-Item -Path (Join-Path $FoundLib "Microsoft.Web.WebView2.WinForms.dll") -Destination $WinFormsDll -Force
    Copy-Item -Path $NativeLoader -Destination $LoaderDll -Force

    Write-Host "[WebView2] Extracted 3 required DLLs to $OutDir (from $FoundLib)"
}
finally {
    if (Test-Path $TempDir) {
        Remove-Item -Path $TempDir -Recurse -Force -ErrorAction SilentlyContinue
    }
}
