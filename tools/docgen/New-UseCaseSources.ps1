param([string]$Root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path)

$ErrorActionPreference = 'Stop'
$names = @{
    1 = 'User'; 2 = 'Sales'; 3 = 'Production'; 4 = 'Purchase'; 5 = 'Inventory'
    6 = 'Accounting'; 7 = 'Report'; 8 = 'Settings'; 10 = 'Controlling'
    11 = 'Quality'; 12 = 'Maintenance'; 13 = 'CRM'; 14 = 'Human Resources'
    15 = 'Project'; 16 = 'Supply Chain'
}
$primary = @{
    1 = 'Operational user'; 2 = 'Operational user'; 3 = 'Operational user'
    4 = 'Operational user'; 5 = 'Operational user'; 6 = 'Finance user'
    7 = 'Manager or analyst'; 8 = 'System administrator'; 10 = 'Finance user'
    11 = 'Operational user'; 12 = 'Operational user'; 13 = 'Operational user'
    14 = 'Operational user'; 15 = 'Operational user'; 16 = 'Operational user'
}
$fallback = @{
    '3.1' = 'BOM and BOM Groups'; '3.2' = 'Production Plans'; '3.3' = 'Material Requisitions'
    '3.4' = 'Production Inbound'; '3.5' = 'Production Routing'; '3.6' = 'Master Production Schedule'
    '3.7' = 'Material Requirements Planning'; '3.8' = 'Work Orders'; '3.9' = 'Capacity and Shop Floor'
    '10.1' = 'Cost Centers'; '10.2' = 'Profit Centers'; '10.3' = 'Product Costing'; '10.4' = 'Budgets and Variances'
    '11.1' = 'Incoming Inspection'; '11.2' = 'In-process Inspection'; '11.3' = 'Nonconformance'; '11.4' = 'Quality Analysis'
    '12.1' = 'Equipment'; '12.2' = 'Preventive Maintenance'; '12.3' = 'Maintenance Orders'; '12.4' = 'Spare Parts'
    '13.1' = 'Sales Leads'; '13.2' = 'Sales Opportunities'; '13.3' = 'Customer Interactions'; '13.4' = 'Marketing Campaigns'; '13.5' = 'Service Tickets'
    '14.1' = 'Employee Records'; '14.2' = 'Workforce Assignment'; '14.3' = 'Attendance'; '14.4' = 'Payroll'
    '14.5' = 'Leave'; '14.6' = 'Recruitment'; '14.7' = 'Performance Reviews'; '14.8' = 'Training'
    '15.1' = 'Projects'; '15.2' = 'Project Budgets'; '15.3' = 'Project Time'; '15.4' = 'Resource Reservations'; '15.5' = 'Milestones'; '15.6' = 'Project Billing'
    '16.1' = 'Demand Forecasts'; '16.2' = 'Transport Planning'; '16.3' = 'Supplier Collaboration'
}
$sourceDir = Join-Path $Root 'docs\05-doc-sources\srs\usecases'
New-Item -ItemType Directory -Force -Path $sourceDir | Out-Null
$utf8 = New-Object System.Text.UTF8Encoding($false)
$modules = @{}
$subfunctions = @{}
$approvals = @{}
$views = @{}

Get-ChildItem (Join-Path $Root 'docs\02-modules') -Filter requirements.md -Recurse | ForEach-Object {
    $content = Get-Content -LiteralPath $_.FullName -Encoding UTF8
    foreach ($line in $content) {
        if ($line -match '^\|\s*(\d+)\.(\d+)\s*\|\s*([^|]+?)\s*\|') {
            $number = [int]$Matches[1]
            $sub = [int]$Matches[2]
            $label = $Matches[3].Trim()
            if ($names.ContainsKey($number) -and $label -notmatch '[\u3400-\u9FFF]') {
                $subfunctions["$number.$sub"] = $label
            }
        }
        if ($line -match '^\|\s*REQ_F411(\d+)\.(\d+)\.(\d+)\s*\|') {
            $number = [int]$Matches[1]
            $sub = [int]$Matches[2]
            if ($names.ContainsKey($number)) {
                $key = "$number.$sub"
                $modules[$key] = $true
                if ($line -match '(?i)\b(approve|approval|reject|review)\b') { $approvals[$key] = $true }
                if ($line -match '(?i)\b(view|list|search|read)\b') { $views[$key] = $true }
            }
        }
    }
}

$general = @(
    'The diagram shows the principal user classes and the functional modules covered by this specification. Permissions and company data scope still govern each operation.'
    ''
    '```mermaid'
    'flowchart LR'
    '    admin["System administrator"]'
    '    steward["Master data steward"]'
    '    operations["Operational user"]'
    '    approver["Approver"]'
    '    finance["Finance user"]'
    '    analyst["Manager or analyst"]'
    '    reader["Read-only user"]'
)
foreach ($number in ($names.Keys | Sort-Object)) {
    if (-not ($modules.Keys | Where-Object { $_ -like "$number.*" })) { continue }
    $label = $names[$number].Replace('"', "'")
    $general += "    m$number([`"$label`"] )".Replace('] )', '])')
    switch ($number) {
        1 { $actors = @('operations', 'admin', 'reader') }
        2 { $actors = @('operations', 'approver', 'reader') }
        3 { $actors = @('operations', 'approver', 'reader') }
        4 { $actors = @('operations', 'approver', 'reader') }
        5 { $actors = @('operations', 'approver', 'reader') }
        6 { $actors = @('finance', 'approver', 'reader') }
        7 { $actors = @('analyst', 'finance', 'reader') }
        8 { $actors = @('admin', 'steward') }
        10 { $actors = @('finance', 'analyst') }
        default { $actors = @('operations', 'approver', 'reader') }
    }
    foreach ($actor in $actors) { $general += "    $actor --> m$number" }
}
$general += @('```', '', 'Figure 4.1 General Use Case Diagram')
[System.IO.File]::WriteAllText((Join-Path $sourceDir 'general.md'), ($general -join "`n") + "`n", $utf8)
Get-ChildItem -LiteralPath $sourceDir -Filter 'module-*.md' | Remove-Item -Force

foreach ($number in ($names.Keys | Sort-Object)) {
    $keys = @($modules.Keys | Where-Object { $_ -like "$number.*" } | Sort-Object { [int]($_.Split('.')[1]) })
    if ($keys.Count -eq 0) { continue }
    $partCount = [int][Math]::Ceiling($keys.Count / 12.0)
    for ($start = 0; $start -lt $keys.Count; $start += 12) {
        $partNumber = [int]($start / 12) + 1
        $last = [Math]::Min($start + 11, $keys.Count - 1)
        $partKeys = @($keys[$start..$last])
        $lines = @(
            "The $($names[$number]) use cases below correspond to the defined sub-functions. Access is subject to role permissions and company scope."
            ''
            '```mermaid'
            'flowchart LR'
            "    actor[`"$($primary[$number])`"]"
        )
        if ($number -eq 8) { $lines += '    steward["Master data steward"]' }
        $hasApprover = $false
        $hasReader = $false
        foreach ($key in $partKeys) {
            $sub = [int]($key.Split('.')[1])
            $label = if ($subfunctions.ContainsKey($key)) { $subfunctions[$key] } elseif ($fallback.ContainsKey($key)) { $fallback[$key] } else { throw "Missing use case label: $key" }
            $label = $label.Replace('"', "'").Replace([char]0xFF08, '(').Replace([char]0xFF09, ')')
            $lines += "    u$sub([`"$sub $label`"] )".Replace('] )', '])')
            $caseActor = if ($number -eq 8 -and ($sub -le 16 -or $sub -ge 34)) { 'steward' } else { 'actor' }
            $lines += "    $caseActor --> u$sub"
            if ($approvals.ContainsKey($key)) {
                $hasApprover = $true
                $lines += "    approver --> u$sub"
            }
            if ($views.ContainsKey($key) -and $number -ne 8) {
                $hasReader = $true
                $lines += "    reader --> u$sub"
            }
        }
        if ($hasApprover) { $lines += '    approver["Approver"]' }
        if ($hasReader) { $lines += '    reader["Read-only user"]' }
        $caption = "Figure 4.1.1.$number $($names[$number]) Use Case Diagram"
        $fileName = "module-{0:00}.md" -f $number
        if ($partCount -gt 1) {
            $caption += " (Part $partNumber of $partCount)"
            $fileName = "module-{0:00}-part-{1:00}.md" -f $number, $partNumber
        }
        $lines += @('```', '', $caption)
        [System.IO.File]::WriteAllText((Join-Path $sourceDir $fileName), ($lines -join "`n") + "`n", $utf8)
    }
}
