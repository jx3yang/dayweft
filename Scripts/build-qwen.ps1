# Build just the CPU helper for 64-bit Windows with AVX2.
# Requires Git, CMake and Visual Studio's Desktop development with C++ workload.
param([Parameter(Mandatory)][string] $Destination)

$ErrorActionPreference = 'Stop'
$revision = '7b923e60af99239b876f33c192b736623ab573cf' # llama.cpp v1.2.0
$stage = Join-Path ([IO.Path]::GetTempPath()) ("dayweft-qwen-" + [Guid]::NewGuid().ToString('N'))
$src = Join-Path $stage 'src'
$build = Join-Path $stage 'build'
New-Item -Path $stage -ItemType Directory | Out-Null
try {
    git init -q $src
    if ($LASTEXITCODE) { throw 'Cannot initialize llama.cpp checkout' }
    git -C $src fetch --depth 1 --no-tags https://github.com/ggml-org/llama.cpp.git $revision
    if ($LASTEXITCODE) { throw 'Cannot fetch pinned llama.cpp source' }
    git -C $src -c core.autocrlf=false checkout -q --detach $revision
    if ($LASTEXITCODE) { throw 'Cannot check out pinned llama.cpp source' }

    # Match the LF source tree even on a Windows checkout of Dayweft.
    $patch = Join-Path $stage 'stdin.patch'
    $text = [IO.File]::ReadAllText((Join-Path $PSScriptRoot 'qwen-stdin.patch'))
    [IO.File]::WriteAllText($patch, $text.Replace("`r`n", "`n"))
    git -C $src apply $patch
    if ($LASTEXITCODE) { throw 'Cannot apply the in-memory image patch' }

    # The upstream Visual Studio generator already enables MultiToolTask.
    $options = @(
        '-A', 'x64', '-DCMAKE_MSVC_RUNTIME_LIBRARY=MultiThreaded',
        '-DBUILD_SHARED_LIBS=OFF', '-DGGML_NATIVE=OFF', '-DGGML_AVX2=ON',
        '-DGGML_OPENMP=OFF', '-DLLAMA_OPENSSL=OFF', '-DMTMD_VIDEO=OFF',
        '-DLLAMA_SUBPROCESS=OFF', '-DLLAMA_BUILD_SERVER=OFF', '-DLLAMA_BUILD_APP=OFF',
        '-DLLAMA_BUILD_TESTS=OFF', '-DLLAMA_BUILD_EXAMPLES=OFF'
    )
    cmake -S $src -B $build @options
    if ($LASTEXITCODE) { throw 'Cannot configure llama.cpp' }
    cmake --build $build --config Release --target llama-mtmd-cli --parallel
    if ($LASTEXITCODE) { throw 'Cannot build the image helper' }

    New-Item -Path $Destination -ItemType Directory -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $src 'LICENSE') -Destination (Join-Path $Destination 'llama-LICENSE.txt')
    Copy-Item -LiteralPath (Join-Path $build 'bin/Release/llama-mtmd-cli.exe') -Destination (Join-Path $Destination 'dayweft-qwen.exe')
} finally {
    Remove-Item -LiteralPath $stage -Recurse -Force
}
