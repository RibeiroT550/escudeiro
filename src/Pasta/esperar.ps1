# Espera a proxima pergunta do Escudeiro, imprime o JSON dela e termina.
# -Limite: segundos ate desistir (0 = espera sem limite). Sem pergunta, imprime SEM_PERGUNTA.
param([int]$Limite = 0)
$utf8 = New-Object System.Text.UTF8Encoding $false
[Console]::OutputEncoding = $utf8
$raiz = Split-Path -Parent $PSScriptRoot
$sinal = Join-Path $PSScriptRoot 'ia.txt'
$inicio = Get-Date
while ($true) {
    $abertas = foreach ($jogo in Get-ChildItem -LiteralPath $raiz -Directory) {
        $dir = Join-Path $jogo.FullName 'perguntas'
        if (-not (Test-Path -LiteralPath $dir)) { continue }
        foreach ($p in Get-ChildItem -LiteralPath $dir -Filter '*.json') {
            if (-not (Test-Path -LiteralPath (Join-Path $jogo.FullName "respostas\$($p.Name)"))) { $p }
        }
    }
    $prox = $abertas | Sort-Object Name | Select-Object -First 1
    try {
        $texto = 'ouvindo'
        if ($prox) { $texto = $prox.BaseName }
        [IO.File]::WriteAllText($sinal, $texto, $utf8)
    } catch { }
    if ($prox) {
        [Console]::WriteLine([IO.File]::ReadAllText($prox.FullName, $utf8))
        exit 0
    }
    if ($Limite -gt 0 -and ((Get-Date) - $inicio).TotalSeconds -ge $Limite) {
        [Console]::WriteLine('SEM_PERGUNTA')
        exit 0
    }
    Start-Sleep -Milliseconds 700
}
