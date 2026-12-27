# Espera a proxima pergunta do Escudeiro, imprime o JSON dela e termina.
# -Limite: segundos ate desistir (0 = espera sem limite). Sem pergunta, imprime SEM_PERGUNTA.
param([int]$Limite = 0)
$utf8 = New-Object System.Text.UTF8Encoding $false
[Console]::OutputEncoding = $utf8
$raiz = Split-Path -Parent $PSScriptRoot
$sinal = Join-Path $PSScriptRoot 'ia.txt'
$inicio = Get-Date
# Copia do print da vez, sempre no mesmo lugar: a IA abre junto com a pergunta e poupa uma ida e volta.
$copia = Join-Path $PSScriptRoot 'print.jpg'
Remove-Item -LiteralPath $copia -Force -ErrorAction SilentlyContinue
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
        $json = [IO.File]::ReadAllText($prox.FullName, $utf8)
        try {
            $print = Join-Path (Split-Path -Parent $prox.DirectoryName) "prints\$($prox.BaseName).jpg"
            if (Test-Path -LiteralPath $print) { Copy-Item -LiteralPath $print -Destination $copia -Force }
        } catch { }
        [Console]::WriteLine($json)
        exit 0
    }
    if ($Limite -gt 0 -and ((Get-Date) - $inicio).TotalSeconds -ge $Limite) {
        [Console]::WriteLine('SEM_PERGUNTA')
        exit 0
    }
    Start-Sleep -Milliseconds 700
}
