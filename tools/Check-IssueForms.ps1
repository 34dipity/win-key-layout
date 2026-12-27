$ErrorActionPreference = 'Stop'
$directory = Join-Path $PSScriptRoot '../.github/ISSUE_TEMPLATE'
$advisory = 'https://github.com/34dipity/win-key-layout/security/advisories/new'

function Read-IssueTemplate([string]$name) {
    $path = Join-Path $directory "$name.yml"
    $json = @(yq eval -o=json -I=0 '.' $path)
    if ($LASTEXITCODE -or $json.Count -ne 1) { throw "Expected one YAML document in $path." }
    ConvertFrom-Json -InputObject $json[0] -AsHashtable
}

function Get-FormError($form, [string[]]$required) {
    if (!$form.name -or !$form.description) { return 'Missing name or description' }
    $intro = $form.body[0]
    $notice = $intro.attributes.value
    if ($intro.type -cne 'markdown' -or !$notice -or !$notice.Contains($advisory)) {
        return 'Missing private reporting link before the fields'
    }
    if ($notice -notmatch 'fictional text') { return 'Missing example privacy instructions' }
    $fields = @{}
    $labels = @{}
    foreach ($field in $form.body | Select-Object -Skip 1) {
        if ($field.type -cnotin 'input', 'textarea') { return 'Unexpected field type' }
        if ($field.id -cnotmatch '^[a-z0-9_-]+$' -or $fields.ContainsKey($field.id)) {
            return 'Invalid or repeated field identifier'
        }
        $label = $field.attributes.label
        if ([string]::IsNullOrWhiteSpace($label) -or $labels.ContainsKey($label)) { return 'Missing or repeated label' }
        $labels[$label] = $true
        $fields[$field.id] = $field.validations.required -is [bool] -and $field.validations.required
    }
    foreach ($id in $required) {
        if (!$fields[$id]) { return "Missing required field $id" }
    }
}

$config = Read-IssueTemplate 'config'
if ($config.contact_links.url -cnotcontains $advisory) { throw 'Missing private reporting option.' }
$templates = @{
    'bug' = 'setup', 'steps', 'expected', 'actual'
    'layout' = 'layout', 'reference', 'example'
}
foreach ($name in $templates.Keys) {
    $form = Read-IssueTemplate $name
    $errorText = Get-FormError $form $templates[$name]
    if ($errorText) { throw "$name.yml - $errorText." }

    foreach ($damage in @(
        { $sample.body[0].attributes.value = '' }
        { $sample.body[0].attributes.value = $advisory }
        { $sample.body[1].attributes.label = ' ' }
        { $sample.body[1].id = $sample.body[2].id }
        { $sample.body[1].validations.required = $false }
        { $sample.body[1].validations.required = 'true' }
    )) {
        $sample = $form | ConvertTo-Json -Depth 12 | ConvertFrom-Json -AsHashtable
        & $damage
        if (!(Get-FormError $sample $templates[$name])) { throw "Accepted an invalid $name form." }
    }
}
Write-Output 'Checked both issue forms and the private reporting option.'
