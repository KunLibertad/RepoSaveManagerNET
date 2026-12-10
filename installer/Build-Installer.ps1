param([string] $InnoCompiler)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$project = Join-Path $root 'RepoSaveManagerNET/RepoSaveManagerNET.csproj'
$version = ([xml](Get-Content -LiteralPath $project -Raw)).Project.PropertyGroup.Version
$output = Join-Path $root 'artifacts/installer'

if (-not $InnoCompiler) {
    $InnoCompiler = (Get-Command ISCC.exe -ErrorAction SilentlyContinue).Source
}
if (-not $InnoCompiler) {
    $InnoCompiler = Join-Path ${env:ProgramFiles(x86)} 'Inno Setup 6/ISCC.exe'
}
if (-not (Test-Path -LiteralPath $InnoCompiler -PathType Leaf)) {
    throw 'Inno Setup 6 is required. Use -InnoCompiler to specify the path to ISCC.exe.'
}

$payload = Join-Path $root ('RepoSaveManagerNET/obj/installer/' + [guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $output, $payload -Force | Out-Null

try {
    dotnet publish $project --configuration Release --runtime win-x64 --self-contained true --output $payload --source https://api.nuget.org/v3/index.json
    if ($LASTEXITCODE -ne 0) { throw "dotnet publish failed ($LASTEXITCODE)." }

    # Include the licenses and notices of the exact runtime packs in this publish.
    $deps = Get-Content -LiteralPath (Join-Path $payload 'RepoSaveManagerNET.deps.json') -Raw | ConvertFrom-Json
    $assetsPath = Join-Path (Split-Path -Parent $project) 'obj/project.assets.json'
    $assets = Get-Content -LiteralPath $assetsPath -Raw | ConvertFrom-Json
    foreach ($library in $deps.libraries.PSObject.Properties.Name) {
        if ($library -notlike 'runtimepack.*') { continue }
        $package = $library.Substring('runtimepack.'.Length).ToLowerInvariant()
        $packageDir = $assets.packageFolders.PSObject.Properties.Name | ForEach-Object {
            Join-Path $_ $package
        } | Where-Object { Test-Path -LiteralPath $_ -PathType Container } | Select-Object -First 1
        if (-not $packageDir) { throw "Could not locate runtime pack $package." }

        $noticeDir = Join-Path $payload "licenses/$package"
        $notices = Get-ChildItem -LiteralPath $packageDir -File |
            Where-Object Name -Match '^(license|third-party-notices)(\.txt)?$'
        if (-not $notices) { throw "Could not locate notices for $package." }
        New-Item -ItemType Directory -Path $noticeDir -Force | Out-Null
        $notices | Copy-Item -Destination $noticeDir
    }

    $iss = Join-Path $PSScriptRoot 'RepoSaveManagerNET.iss'
    & $InnoCompiler '/Q' "/DAppVersion=$version" "/DPayloadDir=$payload" "/O$output" $iss
    if ($LASTEXITCODE -ne 0) { throw "Inno Setup failed ($LASTEXITCODE)." }
}
finally {
    $staging = (Resolve-Path -LiteralPath (Join-Path $root 'RepoSaveManagerNET/obj/installer')).Path
    $resolvedPayload = (Resolve-Path -LiteralPath $payload).Path
    if ([IO.Path]::GetDirectoryName($resolvedPayload) -eq $staging) {
        Remove-Item -LiteralPath $resolvedPayload -Recurse -Force
    }
}
