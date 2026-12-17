# Explicit setup only. No downloads or network requests from Dayweft itself.
param([Parameter(Mandatory)][string]$Destination)
$ErrorActionPreference = 'Stop'
$base = 'https://huggingface.co/Qwen/Qwen3-VL-2B-Instruct-GGUF/resolve/52d6c8ffea26cc873ac5ad116f8631268d7eb503'
$folder = (New-Item -Path $Destination -ItemType Directory -Force).FullName
function Install-ModelFile([string]$RemoteName, [string]$LocalName, [string]$Digest) {
    $target = Join-Path $folder $LocalName
    if (Test-Path -LiteralPath $target) {
        if ((Get-FileHash -LiteralPath $target -Algorithm SHA256).Hash -eq $Digest) { return }
        throw "Existing $LocalName has a different checksum. Move it aside before installing."
    }
    $partial = "$target.$([guid]::NewGuid()).partial"
    try {
        & curl.exe --proto '=https' --proto-redir '=https' --fail --location --retry 3 --silent --show-error --output $partial "$base/$RemoteName"
        if ($LASTEXITCODE -ne 0 -or (Get-FileHash -LiteralPath $partial -Algorithm SHA256).Hash -ne $Digest) {
            throw "Unable to verify $LocalName"
        }
        Move-Item -LiteralPath $partial -Destination $target
    } finally {
        if (Test-Path -LiteralPath $partial) { Remove-Item -LiteralPath $partial }
    }
}
Install-ModelFile 'Qwen3VL-2B-Instruct-Q4_K_M.gguf' 'qwen.gguf' '089d75c52f4b7ffc56ba998ffc50aae89fcafc755f9e7208aacca281dca6c2ae'
Install-ModelFile 'mmproj-Qwen3VL-2B-Instruct-Q8_0.gguf' 'mmproj.gguf' 'f9a68fabba69c3b81e153367b2c7521030b0fa8bb0de400c9599c8e6725f9c82'
