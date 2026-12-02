param(
    [Parameter(Mandatory)]
    [string]$GitHubRepository,
    [string]$Tag = 'v0.1.17',
    [string]$OutputPath = "$PSScriptRoot/build"
)
$ErrorActionPreference = 'Stop'
if ($GitHubRepository -notmatch '^[A-Za-z0-9][A-Za-z0-9-]*/[A-Za-z0-9_.-]+$') {
    throw 'GitHubRepository muss das Format OWNER/REPO haben.'
}

$package = Join-Path $OutputPath 'latest.zip'
$manifest = Join-Path $OutputPath 'HousingBoard.json'
if (!(Test-Path -LiteralPath $package) -or !(Test-Path -LiteralPath $manifest)) {
    throw 'Zuerst build.ps1 ausführen.'
}

$repository = "https://github.com/$GitHubRepository"
$encodedTag = [Uri]::EscapeDataString($Tag)
$download = "$repository/releases/download/$encodedTag/latest.zip"
$entry = Get-Content -LiteralPath $manifest -Raw | ConvertFrom-Json
$entry | Add-Member -NotePropertyMembers @{
    IconUrl = "https://raw.githubusercontent.com/$GitHubRepository/$encodedTag/images/icon.png"
    RepoUrl = $repository
    DownloadLinkInstall = $download
    DownloadLinkUpdate = $download
}
ConvertTo-Json -InputObject @($entry) -Depth 6 | Set-Content -Encoding utf8 (Join-Path $OutputPath 'repo.json')


















