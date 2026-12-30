# Espera a proxima pergunta do HudMate, imprime o JSON dela e termina.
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
    # So as mais novas: isto roda durante a partida inteira, e o historico cresce sem parar.
    $abertas = foreach ($jogo in [IO.Directory]::GetDirectories($raiz)) {
        $dir = [IO.Path]::Combine($jogo, 'perguntas')
        if (-not [IO.Directory]::Exists($dir)) { continue }
        foreach ($p in ([IO.Directory]::GetFiles($dir, '*.json') | Sort-Object | Select-Object -Last 30)) {
            if (-not [IO.File]::Exists([IO.Path]::Combine($jogo, 'respostas', [IO.Path]::GetFileName($p)))) { [IO.FileInfo]$p }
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
        [Console]::WriteLine('[[SEM_PERGUNTA]]')
        exit 0
    }
    Start-Sleep -Milliseconds 700
}
