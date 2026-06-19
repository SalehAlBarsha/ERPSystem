$path = 'C:\Users\Saleh\.gemini\antigravity\brain\32fe0ff6-c8de-40b8-9772-1a66afe8adb1\.system_generated\logs\transcript_full.jsonl'
# Read using UTF-8 explicitly
$contentObj = [System.IO.File]::ReadAllLines($path, [System.Text.Encoding]::UTF8)
foreach ($line in $contentObj) {
    if ([string]::IsNullOrWhiteSpace($line)) { continue }
    try {
        $json = ConvertFrom-Json $line
        if ($json.step_index -eq 5023) {
            $rep = $json.tool_calls[0].args.ReplacementContent
            [System.IO.File]::WriteAllText('C:\Users\Saleh\.gemini\antigravity\brain\32fe0ff6-c8de-40b8-9772-1a66afe8adb1\scratch\code_5023_utf8.txt', $rep, [System.Text.Encoding]::UTF8)
            Write-Output "Successfully wrote 5023 in UTF8."
            return
        }
    } catch {
        # ignore
    }
}
