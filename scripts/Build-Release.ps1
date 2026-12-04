[CmdletBinding()]
param(
    [ValidateSet('x64', 'arm64', 'x86')]
    [string[]] $Architecture = @('x64', 'arm64', 'x86'),
    [string] $InnoCompiler = 'ISCC.exe',
    [switch] $ZipOnly
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'TrayDrop.csproj'
[xml] $projectXml = Get-Content -LiteralPath $project -Raw
$version = $projectXml.SelectSingleNode('/Project/PropertyGroup/Version').InnerText
$buildRoot = Join-Path $root ('artifacts\build-' + [guid]::NewGuid())
$releaseRoot = Join-Path $root "artifacts\github\$version"
New-Item -ItemType Directory -Force -Path $buildRoot, $releaseRoot | Out-Null

if (!$ZipOnly) {
    $compiler = (Get-Command $InnoCompiler -CommandType Application).Source
}

$assets = foreach ($arch in ($Architecture | Select-Object -Unique)) {
    $payload = Join-Path $buildRoot $arch
    $platform = if ($arch -eq 'arm64') { 'ARM64' } else { $arch }
    $publishArgs = @(
        'publish', $project, '-c', 'Release', '-r', "win-$arch", '--self-contained', 'true',
        "-p:Platform=$platform", '-p:WindowsPackageType=None', '-p:WindowsAppSDKSelfContained=true',
        '-p:AppxBundle=Never', '-p:GenerateAppxPackageOnBuild=false', '-p:AppxPackageSigningEnabled=false',
        '-p:BuildAppxUploadPackageForUap=false', '-p:PublishProfile=', '-p:DebugType=None',
        '-o', $payload
    )
    & dotnet @publishArgs | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "Publish failed for $arch." }

    foreach ($file in @('TrayDrop.exe', 'TrayDrop.pri', 'coreclr.dll', 'Microsoft.UI.Xaml.dll', 'Assets\FileTray.ico')) {
        if (!(Test-Path -LiteralPath (Join-Path $payload $file) -PathType Leaf)) {
            throw "Missing $file in the $arch publish output."
        }
    }
    Copy-Item -LiteralPath (Join-Path $root 'LICENSE') -Destination $payload
    $restore = Get-Content -LiteralPath (Join-Path $root 'obj\project.assets.json') -Raw | ConvertFrom-Json -AsHashtable
    $packagePaths = @($restore.libraries.Values | Where-Object type -eq 'package' | ForEach-Object { $_.path })
    foreach ($framework in $restore.project.frameworks.Values) {
        foreach ($dependency in $framework.downloadDependencies) {
            if ($dependency.name -like "*Runtime.win-$arch") {
                $runtimeVersion = ($dependency.version -split '[\[,\] ]+')[1]
                $packagePaths += "$($dependency.name.ToLowerInvariant())/$runtimeVersion"
            }
        }
    }
    foreach ($packagePath in ($packagePaths | Sort-Object -Unique)) {
        foreach ($packageRoot in $restore.packageFolders.Keys) {
            $packageDirectory = Join-Path $packageRoot $packagePath
            if (!(Test-Path -LiteralPath $packageDirectory -PathType Container)) { continue }
            $notices = Get-ChildItem -LiteralPath $packageDirectory -File |
                Where-Object Name -Match '^(license|third.?party.?notices)(\..*)?$'
            if ($notices) {
                $noticeDirectory = Join-Path $payload "ThirdPartyNotices/$packagePath"
                New-Item -ItemType Directory -Path $noticeDirectory -Force | Out-Null
                Copy-Item -LiteralPath $notices.FullName -Destination $noticeDirectory
            }
            break
        }
    }

    $zip = Join-Path $releaseRoot "TrayDrop-$version-windows-$arch-zip.zip"
    Compress-Archive -Path (Join-Path $payload '*') -DestinationPath $zip -Force
    Get-Item -LiteralPath $zip

    if (!$ZipOnly) {
        $compilerArgs = @("/DAppVersion=$version", "/DAppArch=$arch", "/DPayloadPath=$payload",
            "/DOutputPath=$releaseRoot", (Join-Path $PSScriptRoot 'TrayDrop.iss'))
        & $compiler @compilerArgs | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "Installer compilation failed for $arch." }
        Get-Item -LiteralPath (Join-Path $releaseRoot "TrayDrop-$version-windows-$arch-setup.exe")
    }
}

$assets | Sort-Object Name | ForEach-Object {
    $hash = (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    "$hash  $($_.Name)"
} | Set-Content -LiteralPath (Join-Path $releaseRoot 'SHA256SUMS.txt') -Encoding ascii
Write-Host "Release assets: $releaseRoot"
