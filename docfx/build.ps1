<#
.SYNOPSIS
Builds the documentation website: the pages of docs and the reference of the code, made from its XML comments.

.EXAMPLE
./docfx/build.ps1 -Serve
Builds the website, then shows it on http://localhost:8080.
#>
[CmdletBinding()]
param([switch]$Serve)

$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$repository = 'https://github.com/hack4impact/moisson-project/blob/main/'
$utf8 = New-Object Text.UTF8Encoding $false
$pages = Join-Path $PSScriptRoot 'docs'

# Only the pages in Git are copied, so a file of the client left in the folder is never published.
Push-Location $root
try {
    $files = git -c core.quotepath=off ls-files 'docs/*.md' 'docs/database/images/*'
    if (Test-Path $pages) { Remove-Item $pages -Recurse -Force }
    foreach ($file in $files) {
        $target = Join-Path $PSScriptRoot $file
        New-Item (Split-Path $target) -ItemType Directory -Force | Out-Null
        if ($file -notlike '*.md') { Copy-Item $file $target; continue }

        # A link to a file that is not in the website opens it on GitHub.
        $folder = Split-Path (Join-Path $root $file)
        $text = [regex]::Replace([IO.File]::ReadAllText((Join-Path $root $file)), '\]\((?!https?:|#|mailto:)([^)#\s]+)(#[^)\s]*)?\)', {
            param($link)
            $path = [IO.Path]::GetFullPath((Join-Path $folder $link.Groups[1].Value)).Substring($root.Length + 1).Replace('\', '/')
            if ($files -contains $path) { $link.Value } else { "]($repository$path$($link.Groups[2].Value))" }
        })
        [IO.File]::WriteAllText($target, $text, $utf8)
    }

    Copy-Item (Join-Path $PSScriptRoot 'docs-toc.yml') (Join-Path $pages 'toc.yml')
    dotnet tool restore
    if ($LASTEXITCODE -ne 0) { throw 'The tools could not be restored.' }
    if ($Serve) { dotnet docfx docfx/docfx.json --serve } else { dotnet docfx docfx/docfx.json }
    if ($LASTEXITCODE -ne 0) { throw 'The website was not built.' }
}
finally { Pop-Location }
