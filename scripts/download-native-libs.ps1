<#
.SYNOPSIS
    Downloads native XGBoost libraries from Python wheels
.DESCRIPTION
    Downloads XGBoost Python wheels from PyPI or an explicitly pinned upstream
    release build and extracts native libraries for the supported platforms.
.PARAMETER XGBoostVersion
    The XGBoost version to download (3.5.0 or later)
.PARAMETER ReleaseBuildCommit
    The full upstream release commit SHA, used to select release-build wheels instead of PyPI.
.PARAMETER OutputDir
    The output directory where native libraries will be extracted (default: ./native)
.EXAMPLE
    .\download-native-libs.ps1 -XGBoostVersion "3.5.0" -ReleaseBuildCommit "e7af83f73036892b4f82b08f73efe06b3904e392"
#>

param(
    [Parameter(Mandatory=$true)]
    [string]$XGBoostVersion,

    [Parameter(Mandatory=$false)]
    [ValidatePattern('^[0-9a-fA-F]{40}$')]
    [string]$ReleaseBuildCommit,

    [Parameter(Mandatory=$false)]
    [string]$OutputDir = "native",

    [Parameter(Mandatory=$false)]
    [string]$TempDir = "temp_downloads"
)

$ErrorActionPreference = "Stop"

if ([version]$XGBoostVersion -lt [version]"3.5") {
    throw "This script requires XGBoost 3.5.0 or later."
}

# Ensure we're in the repository root
$scriptDir = Split-Path -Parent $MyInvocation.MyCommand.Path
$repoRoot = Split-Path -Parent $scriptDir
Set-Location $repoRoot

# Function to extract .whl files (which are just ZIP files)
function Extract-WheelFile {
    param(
        [string]$WheelPath,
        [string]$DestinationPath
    )

    Write-Host "Extracting $WheelPath to $DestinationPath..."

    # Create destination if it doesn't exist
    if (-not (Test-Path $DestinationPath)) {
        New-Item -ItemType Directory -Path $DestinationPath -Force | Out-Null
    }

    # Extract using .NET (wheel files are zip files)
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [System.IO.Compression.ZipFile]::ExtractToDirectory($WheelPath, $DestinationPath)
}

# Function to find and copy native library from extracted wheel
function Copy-NativeLibrary {
    param(
        [string]$ExtractedPath,
        [string]$DestinationPath,
        [string]$LibraryPattern
    )

    Write-Host "Searching for native library with pattern: $LibraryPattern"

    # Find the library file
    $libFiles = Get-ChildItem -Path $ExtractedPath -Recurse -Filter $LibraryPattern

    if ($libFiles.Count -eq 0) {
        Write-Warning "No library file found matching pattern: $LibraryPattern"
        return $false
    }

    # Create destination directory
    if (-not (Test-Path $DestinationPath)) {
        New-Item -ItemType Directory -Path $DestinationPath -Force | Out-Null
    }

    # Copy the library file
    foreach ($libFile in $libFiles) {
        $destFile = Join-Path $DestinationPath $libFile.Name
        Write-Host "Copying $($libFile.FullName) to $destFile"
        Copy-Item -Path $libFile.FullName -Destination $destFile -Force
    }

    return $true
}

# Function to download file with progress
function Download-FileWithProgress {
    param(
        [string]$Url,
        [string]$OutputPath
    )

    Write-Host "Downloading from: $Url"
    Write-Host "Saving to: $OutputPath"

    try {
        $webClient = New-Object System.Net.WebClient
        $webClient.DownloadFile($Url, $OutputPath)
        Write-Host "Download completed successfully"
        return $true
    }
    catch {
        Write-Warning "Failed to download from $Url : $_"
        return $false
    }
}

# Main script
Write-Host "=== XGBoost Native Library Downloader ===" -ForegroundColor Cyan
Write-Host "XGBoost Version: $XGBoostVersion"
Write-Host "Output Directory: $OutputDir"
Write-Host ""

# Create temp directory
if (Test-Path $TempDir) {
    throw "Temporary directory already exists: $TempDir. Specify a new path with -TempDir."
}
New-Item -ItemType Directory -Path $TempDir | Out-Null

try {
    if ($ReleaseBuildCommit) {
        $bucketUrl = "https://s3-us-west-2.amazonaws.com/xgboost-nightly-builds"
        $prefix = "release_$XGBoostVersion/$ReleaseBuildCommit/"
        Write-Host "Fetching release-build wheels from $prefix..."
        $listing = Invoke-RestMethod -Uri "${bucketUrl}/?list-type=2&prefix=$prefix" -UseBasicParsing
        if ($listing.ListBucketResult.IsTruncated -eq 'true') {
            throw "Release-build listing is truncated."
        }
        $wheels = @($listing.ListBucketResult.Contents | Where-Object {
            $_.Key -like "${prefix}xgboost-$XGBoostVersion-*.whl"
        } | ForEach-Object {
            [PSCustomObject]@{ filename = ($_.Key -split '/')[-1]; url = "$bucketUrl/$($_.Key)" }
        })
    }
    else {
        Write-Host "Fetching wheel information from PyPI..."
        $pypiUrl = "https://pypi.org/pypi/xgboost/$XGBoostVersion/json"
        $pypiResponse = Invoke-RestMethod -Uri $pypiUrl -UseBasicParsing
        $wheels = $pypiResponse.urls | Where-Object { $_.packagetype -eq "bdist_wheel" }
    }
}
catch {
    Write-Error "Failed to fetch wheel information: $_"
    exit 1
}

# Define platforms and their wheel patterns
$platforms = @(
    @{
        Name = "linux-x64"
        WheelPattern = "*manylinux*x86_64.whl"
        LibraryPatterns = @("libxgboost.so", "libgomp*")
        OutputSubDir = "linux-x64"
    },
    @{
        Name = "osx-x64"
        WheelPattern = "*macosx*x86_64.whl"
        LibraryPatterns = @("libxgboost.dylib")
        OutputSubDir = "osx-x64"
    },
    @{
        Name = "osx-arm64"
        WheelPattern = "*macosx*arm64.whl"
        LibraryPatterns = @("libxgboost.dylib")
        OutputSubDir = "osx-arm64"
    },
    @{
        Name = "win-x64"
        WheelPattern = "*win_amd64.whl"
        LibraryPatterns = @("xgboost.dll")
        OutputSubDir = "win-x64"
    }
)

$successCount = 0
$failCount = 0

foreach ($platform in $platforms) {
    Write-Host ""
    Write-Host "=== Processing $($platform.Name) ===" -ForegroundColor Yellow

    # Find a wheel for this platform
    $matchingWheel = $wheels | Where-Object { $_.filename -like $platform.WheelPattern } | Select-Object -First 1

    if (-not $matchingWheel) {
        Write-Warning "No wheel found for $($platform.Name) matching pattern: $($platform.WheelPattern)"
        $failCount++
        continue
    }

    $wheelUrl = $matchingWheel.url
    $wheelFilename = $matchingWheel.filename
    $wheelPath = Join-Path $TempDir $wheelFilename
    $extractPath = Join-Path $TempDir "$($platform.Name)_extracted"
    $outputPath = Join-Path $OutputDir $platform.OutputSubDir

    Write-Host "Found wheel: $wheelFilename"

    # Download the wheel
    $downloaded = Download-FileWithProgress -Url $wheelUrl -OutputPath $wheelPath

    if (-not $downloaded) {
        Write-Warning "Skipping $($platform.Name) due to download failure"
        $failCount++
        continue
    }

    # Extract the wheel
    try {
        Extract-WheelFile -WheelPath $wheelPath -DestinationPath $extractPath
    }
    catch {
        Write-Warning "Failed to extract wheel for $($platform.Name): $_"
        $failCount++
        continue
    }

    # Copy native libraries (may be multiple patterns per platform)
    $allCopied = $true
    foreach ($pattern in $platform.LibraryPatterns) {
        $copied = Copy-NativeLibrary -ExtractedPath $extractPath -DestinationPath $outputPath -LibraryPattern $pattern

        if (-not $copied) {
            Write-Warning "No file found matching pattern '$pattern' for $($platform.Name)"
            # Only fail if the primary library (first pattern) is missing
            if ($pattern -eq $platform.LibraryPatterns[0]) {
                $allCopied = $false
            }
        }
    }

    if ($allCopied) {
        Write-Host "Successfully processed $($platform.Name)" -ForegroundColor Green
        $successCount++
    }
    else {
        Write-Warning "Failed to copy primary native library for $($platform.Name)"
        $failCount++
    }
}

# Cleanup
Write-Host ""
Write-Host "Cleaning up temporary files..."
Remove-Item -Path $TempDir -Recurse -Force

# Summary
Write-Host ""
Write-Host "=== Summary ===" -ForegroundColor Cyan
Write-Host "Successful: $successCount"
Write-Host "Failed: $failCount"
Write-Host ""
Write-Host "Native libraries have been extracted to: $OutputDir"

if ($failCount -gt 0) {
    Write-Warning "Some platforms failed to download. Please check the messages above."
    exit 1
}

Write-Host "All native libraries downloaded successfully!" -ForegroundColor Green
exit 0
