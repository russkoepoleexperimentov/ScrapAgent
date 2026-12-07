# Keep PowerShell pipelines, Gradle and Java on the same encoding.
$previousInput = [Console]::InputEncoding
$previousOutput = [Console]::OutputEncoding
$previousPipeline = $OutputEncoding
try {
    $utf8 = [Text.UTF8Encoding]::new($false)
    [Console]::InputEncoding = $utf8
    [Console]::OutputEncoding = $utf8
    $OutputEncoding = $utf8
    Push-Location $PSScriptRoot
    try {
        if ($args.Count -gt 0) {
            & .\gradlew.bat --console=plain --quiet run "--args=$($args -join ' ')"
        } else {
            & .\gradlew.bat --console=plain --quiet run
        }
        $runExitCode = $LASTEXITCODE
    } finally {
        Pop-Location
    }
} finally {
    [Console]::InputEncoding = $previousInput
    [Console]::OutputEncoding = $previousOutput
    $OutputEncoding = $previousPipeline
}
exit $runExitCode
