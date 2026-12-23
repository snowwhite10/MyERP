param([string]$Root = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path)

$ErrorActionPreference = 'Stop'
$names = @{
    1 = 'User'; 2 = 'Sales'; 3 = 'Production'; 4 = 'Purchase'; 5 = 'Inventory'
    6 = 'Accounting'; 7 = 'Report'; 8 = 'Settings'; 10 = 'Controlling'
    11 = 'Quality'; 12 = 'Maintenance'; 13 = 'CRM'; 14 = 'Human Resources'
    15 = 'Project'; 16 = 'Supply Chain'
}
$primary = @{
    1 = 'Any signed-in user'; 2 = 'Operational user'; 3 = 'Operational user'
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
# What the approver decides, where the sub-function name does not name it.
$approvalNames = @{ '6.17' = 'Tax Filings'; '8.1' = 'Clients'; '8.2' = 'Suppliers'; '8.29' = 'Submitted Documents' }
$sourceDir = Join-Path $Root 'docs\05-doc-sources\srs\usecases'
New-Item -ItemType Directory -Force -Path $sourceDir | Out-Null
$utf8 = New-Object System.Text.UTF8Encoding($false)
$modules = @{}
$subfunctions = @{}
$approvals = @{}
$rejects = @{}
$views = @{}
$goals = @{}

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
            $item = [int]$Matches[3]
            if ($names.ContainsKey($number)) {
                $key = "$number.$sub"
                $modules[$key] = $true
                # Only the requirement description decides relations; acceptance criteria mention approval too freely.
                $description = @($line.Split('|') | ForEach-Object { $_.Trim() } | Where-Object { $_ -match '^(\[|System )' })[0]
                if ($null -eq $description) { continue }
                if ($description -match '(?i)\bapprove\b') { $approvals[$key] = $true }
                if ($description -match '(?i)\breject\b') { $rejects[$key] = $true }
                if ($description -match '(?i)\b(view|list|search|read|query)\b') { $views[$key] = $true }
                if ($description -match '^System should (?:allow|enable) (?:authorized )?users? to (.+?)\.?$') {
                    $goal = $Matches[1]
                    $goals["$key.$item"] = $goal.Substring(0, 1).ToUpperInvariant() + $goal.Substring(1)
                }
            }
        }
    }
}

# UML source format: see "SRS 4.1 use case diagrams" in README.md (rendered by Word/UseCaseDiagram.cs).
$general = @(
    'The diagram shows the principal user classes and the Phase 1 modules: User, Sales, Purchase, Inventory, Accounting, Report and Settings. An approval use case extends the business use case whose documents it decides. Every user class is also a signed-in user. Permissions and company data scope still govern each operation.'
    ''
    'The Production, Controlling, Quality, Maintenance, CRM, Human Resources, Project and Supply Chain modules belong to Phase 2; their use cases are shown only in the module diagrams of section 4.1.1.'
    ''
    '```usecase'
    'system MyERP - Phase 1'
    'actor left operations Operational user'
    'actor left finance Finance user'
    'actor left analyst Manager or analyst'
    'actor left steward Master data steward'
    'actor left admin System administrator'
    'actor right approver Approver'
    'actor right reader Read-only user'
    'actor right anyone Any signed-in user'
    'case left sales Manage sales|Module 2 Sales'
    'case left purchase Manage purchasing|Module 4 Purchase'
    'case left inventory Manage inventory|Module 5 Inventory'
    'case left accounting Manage accounting|Module 6 Accounting'
    'case left report Analyze reports|Module 7 Report'
    'case left master Maintain master data|Module 8 Settings'
    'case left system Administer the system|Module 8 Settings'
    'case right approve Approve or reject documents|Modules 2, 4, 5, 6 and 8'
    'case right view View permitted records|Modules 2, 4, 5, 6 and 7'
    'case right profile Use homepage and preferences|Module 1 User'
    'link operations sales'
    'link operations purchase'
    'link operations inventory'
    'link finance accounting'
    'link finance report'
    'link analyst report'
    'link steward master'
    'link admin system'
    'extend approve sales'
    'extend approve purchase'
    'extend approve inventory'
    'extend approve accounting'
    'extend approve master'
    'link approver approve'
    'link reader view'
    'link anyone profile'
    '```'
    ''
    'Figure 4.1 General Use Case Diagram (Phase 1)'
)
[System.IO.File]::WriteAllText((Join-Path $sourceDir 'general.md'), ($general -join "`n") + "`n", $utf8)
Get-ChildItem -LiteralPath $sourceDir -Filter 'module-*.md' | Remove-Item -Force

$maxCases = 10
foreach ($number in ($names.Keys | Sort-Object)) {
    $keys = @($modules.Keys | Where-Object { $_ -like "$number.*" } | Sort-Object { [int]($_.Split('.')[1]) })
    if ($keys.Count -eq 0) { continue }

    # One primary actor per diagram keeps the associations free of crossings.
    $groups = @()
    if ($number -eq 8) {
        $isSteward = { $sub = [int]($_.Split('.')[1]); $sub -le 16 -or $sub -ge 34 }
        $groups += , @('Master data steward', @($keys | Where-Object $isSteward))
        $groups += , @('System administrator', @($keys | Where-Object { -not (& $isSteward) }))
    }
    else { $groups += , @($primary[$number], $keys) }

    $parts = @()
    foreach ($group in $groups) {
        $all = @($group[1])
        $size = [int][Math]::Ceiling($all.Count / [Math]::Ceiling($all.Count / $maxCases))
        for ($start = 0; $start -lt $all.Count; $start += $size) {
            $last = [Math]::Min($start + $size, $all.Count) - 1
            $parts += , @($group[0], @($all[$start..$last]))
        }
    }

    $partNumber = 0
    foreach ($part in $parts) {
        $partNumber++
        $partKeys = @($part[1])
        $cases = @(); $extensions = @(); $links = @(); $viewed = @()
        foreach ($key in $partKeys) {
            $id = 'u' + $key.Replace('.', '_')
            $label = if ($subfunctions.ContainsKey($key)) { $subfunctions[$key] } elseif ($fallback.ContainsKey($key)) { $fallback[$key] } else { throw "Missing use case label: $key" }
            $label = $label.Replace([char]0xFF08, '(').Replace([char]0xFF09, ')')
            if ($keys.Count -eq 1) {
                # A module with one sub-function is shown by its individual requirements.
                foreach ($goalKey in @($goals.Keys | Where-Object { $_ -like "$key.*" } | Sort-Object { [int]($_.Split('.')[2]) })) {
                    $goalId = 'u' + $goalKey.Replace('.', '_')
                    $cases += "case left $goalId $goalKey $($goals[$goalKey])"
                    $links += "link primary $goalId"
                }
                continue
            }
            $cases += "case left $id $key $label"
            $links += "link primary $id"
            if ($approvals.ContainsKey($key)) {
                $verb = if ($rejects.ContainsKey($key)) { 'Approve or reject' } else { 'Approve' }
                $subject = if ($approvalNames.ContainsKey($key)) { $approvalNames[$key] } else { $label }
                $extensions += "case right a$id $verb $subject"
                $links += "extend a$id $id"
                $links += "link approver a$id"
            }
            if ($views.ContainsKey($key) -and $number -ne 8) { $viewed += "$key $label" }
        }

        $text = "The $($names[$number]) use cases below correspond to the defined sub-functions and carry their numbers. Access is subject to role permissions and company scope."
        if ($keys.Count -eq 1) { $text = "The $($names[$number]) use cases below correspond to the defined requirements and carry their numbers. Every user class is a signed-in user." }
        if ($viewed.Count -gt 0) {
            if ($viewed.Count -eq $partKeys.Count) { $text += ' Read-only users can view the permitted records of every sub-function in this diagram.' }
            else { $text += " Read-only users can view the permitted records of: $($viewed -join '; ')." }
        }
        if ($number -eq 7) { $text += ' Finance users also use the financial reports (7.5).' }

        $lines = @($text, '', '```usecase', "system MyERP - $($names[$number])", "actor left primary $($part[0])")
        if ($extensions.Count -gt 0) { $lines += 'actor right approver Approver' }
        if ($viewed.Count -gt 0) {
            $lines += 'actor right reader Read-only user'
            $extensions += 'case right view View permitted records'
            $links += 'link reader view'
        }
        $lines += $cases + $extensions + $links
        $caption = "Figure 4.1.1.$number $($names[$number]) Use Case Diagram"
        $fileName = "module-{0:00}.md" -f $number
        if ($parts.Count -gt 1) {
            $caption += " (Part $partNumber of $($parts.Count))"
            $fileName = "module-{0:00}-part-{1:00}.md" -f $number, $partNumber
        }
        $lines += @('```', '', $caption)
        [System.IO.File]::WriteAllText((Join-Path $sourceDir $fileName), ($lines -join "`n") + "`n", $utf8)
    }
}
