# Confere com o HudMate o rascunho da resposta e, se estiver certo, entrega ao jogador.
# Procura sozinho respostas\ID.rascunho. Na terceira tentativa entrega mesmo com avisos, para o jogador nao ficar esperando.
$utf8 = New-Object System.Text.UTF8Encoding $false
[Console]::OutputEncoding = $utf8
$raiz = Split-Path -Parent $PSScriptRoot
$pedido = Join-Path $PSScriptRoot 'conferir.txt'
$volta = Join-Path $PSScriptRoot 'conferido.txt'
$conta = Join-Path $PSScriptRoot 'tentativas.txt'
$orfaos = 0
$prontos = foreach ($jogo in Get-ChildItem -LiteralPath $raiz -Directory) {
    $dir = Join-Path $jogo.FullName 'respostas'
    if (-not (Test-Path -LiteralPath $dir)) { continue }
    foreach ($r in Get-ChildItem -LiteralPath $dir -Filter '*.rascunho') {
        if (-not (Test-Path -LiteralPath (Join-Path $jogo.FullName "perguntas\$($r.BaseName).json"))) { $orfaos++; Remove-Item -LiteralPath $r.FullName; continue }
        if (Test-Path -LiteralPath (Join-Path $dir "$($r.BaseName).json")) { continue }
        [pscustomobject]@{ Id = $r.BaseName; Arquivo = $r.FullName; Pedido = "$($jogo.Name)/respostas/$($r.Name)"; Final = (Join-Path $dir "$($r.BaseName).json") }
    }
}
$r = $prontos | Sort-Object Id | Select-Object -Last 1
if (-not $r) {
    if ($orfaos) { [Console]::WriteLine('[[CANCELADA: o jogador desistiu da pergunta. Espere a proxima.]]') }
    else { [Console]::WriteLine('[[SEM_RASCUNHO: grave a resposta no caminho de responder_em, trocando .json por .rascunho.]]') }
    exit 0
}
$n = 1
if (Test-Path -LiteralPath $conta) {
    $antes = [IO.File]::ReadAllText($conta, $utf8).Split(' ')
    if ($antes[0] -eq $r.Id) { $n = [int]$antes[1] + 1 }
}
[IO.File]::WriteAllText($conta, "$($r.Id) $n", $utf8)

# A resposta antiga sai antes: lida sem parar aqui embaixo, ela impediria o app de gravar a nova.
Remove-Item -LiteralPath $volta -Force -ErrorAction SilentlyContinue
$senha = [guid]::NewGuid().ToString('N')
[IO.File]::WriteAllText("$pedido.tmp", "$senha`n$($r.Pedido)", $utf8)
Move-Item -LiteralPath "$pedido.tmp" -Destination $pedido -Force
$avisos = @()
$conferido = $false
for ($i = 0; $i -lt 40 -and -not $conferido; $i++) {
    Start-Sleep -Milliseconds 150
    try {
        $l = @([IO.File]::ReadAllLines($volta, $utf8))
        if ($l.Count -and $l[0] -eq $senha) { $conferido = $true; $avisos = @($l | Select-Object -Skip 1 | Where-Object { $_ }) }
    } catch { }
}
if (-not $conferido) { Remove-Item -LiteralPath $pedido -ErrorAction SilentlyContinue }
if ($avisos.Count -and $n -lt 3) {
    [Console]::WriteLine("[[CORRIJA o rascunho e rode de novo (tentativa $n de 3):]]")
    $avisos | ForEach-Object { [Console]::WriteLine($_) }
    exit 0
}
Move-Item -LiteralPath $r.Arquivo -Destination $r.Final
if ($avisos.Count) {
    [Console]::WriteLine('[[ENTREGUE COM AVISOS, que o jogador pode notar:]]')
    $avisos | ForEach-Object { [Console]::WriteLine($_) }
}
elseif ($conferido) { [Console]::WriteLine('[[ENTREGUE]]') }
else { [Console]::WriteLine('[[ENTREGUE SEM CONFERIR: o HudMate nao respondeu.]]') }
