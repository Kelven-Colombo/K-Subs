# Gera recursos\icone.ico (16/20/24/32/40/48/64/256 px, quadros em PNG)
# Desenho (padrão visual): quadrado azul-noite arredondado com um balão de legenda em degradê ciano → azul da marca
# contendo duas linhas de "texto".
Add-Type -AssemblyName System.Drawing

$saida = Join-Path $PSScriptRoot '..\recursos\icone.ico'
New-Item -ItemType Directory -Force (Split-Path $saida) | Out-Null

function Novo-Arredondado([float]$x, [float]$y, [float]$w, [float]$h, [float]$r) {
    $p = New-Object System.Drawing.Drawing2D.GraphicsPath
    $d = [Math]::Min(2 * $r, [Math]::Min($w, $h))
    $p.AddArc($x, $y, $d, $d, 180, 90)
    $p.AddArc($x + $w - $d, $y, $d, $d, 270, 90)
    $p.AddArc($x + $w - $d, $y + $h - $d, $d, $d, 0, 90)
    $p.AddArc($x, $y + $h - $d, $d, $d, 90, 90)
    $p.CloseFigure()
    return $p
}
function Cor($hex, $a = 255) {
    $c = [System.Drawing.ColorTranslator]::FromHtml($hex)
    [System.Drawing.Color]::FromArgb($a, $c.R, $c.G, $c.B)
}
function Gradiente($y0, $y1, $c0, $c1) {
    New-Object System.Drawing.Drawing2D.LinearGradientBrush (New-Object System.Drawing.PointF 0, $y0), (New-Object System.Drawing.PointF 0, $y1), $c0, $c1
}

$tamanhos = 16, 20, 24, 32, 40, 48, 64, 256
$pngs = foreach ($t in $tamanhos) {
    $bmp = New-Object System.Drawing.Bitmap $t, $t
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.SmoothingMode = 'AntiAlias'
    $g.PixelOffsetMode = 'HighQuality'
    $g.Clear([System.Drawing.Color]::Transparent)
    $s = $t / 256.0
    $pequeno = $t -le 24

    # Fundo: quadrado escuro arredondado com leve degradê e borda sutil
    $m = if ($pequeno) { 0 } else { 8 * $s }
    $fundo = Novo-Arredondado $m $m ($t - 2 * $m) ($t - 2 * $m) (58 * $s)
    $g.FillPath((Gradiente 0 $t (Cor '#1F3A80') (Cor '#0D1836')), $fundo)
    if (-not $pequeno) {
        $borda = New-Object System.Drawing.Pen (Cor '#FFFFFF' 34), ([Math]::Max(1, 2 * $s))
        $g.DrawPath($borda, $fundo)
    }

    # Balão de legenda azul (com "rabinho" embaixo à esquerda)
    $bx = 40 * $s; $by = 58 * $s; $bw = 176 * $s; $bh = 118 * $s
    if ($pequeno) { $bx = 34 * $s; $by = 50 * $s; $bw = 188 * $s; $bh = 132 * $s }
    $balao = Novo-Arredondado $bx $by $bw $bh (30 * $s)
    $rabo = New-Object System.Drawing.Drawing2D.GraphicsPath
    $rabo.AddPolygon([System.Drawing.PointF[]]@(
        (New-Object System.Drawing.PointF ($bx + 30 * $s), ($by + $bh - 12 * $s)),
        (New-Object System.Drawing.PointF ($bx + 30 * $s), ($by + $bh + 36 * $s)),
        (New-Object System.Drawing.PointF ($bx + 82 * $s), ($by + $bh - 4 * $s))))
    $azul = Gradiente $by ($by + $bh + 36 * $s) (Cor '#4CC9F0') (Cor '#3668D6')
    $g.FillPath($azul, $balao)
    $g.FillPath($azul, $rabo)

    # Linhas de texto (pílulas brancas)
    $alt = [Math]::Max(2.2, 18 * $s)
    $x0 = $bx + 30 * $s
    $l1 = Novo-Arredondado $x0 ($by + 32 * $s) ($bw - 60 * $s) $alt ($alt / 2)
    $l2 = Novo-Arredondado $x0 ($by + 70 * $s) (($bw - 60 * $s) * 0.62) $alt ($alt / 2)
    $g.FillPath((New-Object System.Drawing.SolidBrush (Cor '#FFFFFF')), $l1)
    $g.FillPath((New-Object System.Drawing.SolidBrush (Cor '#FFFFFF' 200)), $l2)

    $g.Dispose()
    $ms = New-Object System.IO.MemoryStream
    if ($t -ge 256) {
        # 256 px: PNG (padrão do Windows Vista+)
        $bmp.Save($ms, [System.Drawing.Imaging.ImageFormat]::Png)
    } else {
        # Tamanhos menores: bitmap 32 bits (DIB) para máxima compatibilidade
        $bw = New-Object System.IO.BinaryWriter $ms
        $bw.Write([uint32]40); $bw.Write([int32]$t); $bw.Write([int32]($t * 2))
        $bw.Write([uint16]1); $bw.Write([uint16]32); $bw.Write([uint32]0)
        $bw.Write([uint32]0); $bw.Write([int32]0); $bw.Write([int32]0); $bw.Write([uint32]0); $bw.Write([uint32]0)
        for ($y = $t - 1; $y -ge 0; $y--) {
            for ($x = 0; $x -lt $t; $x++) {
                $c = $bmp.GetPixel($x, $y)
                $bw.Write([byte]$c.B); $bw.Write([byte]$c.G); $bw.Write([byte]$c.R); $bw.Write([byte]$c.A)
            }
        }
        $linhaMascara = [int]([Math]::Ceiling($t / 32.0) * 4)
        $bw.Write((New-Object byte[] ($linhaMascara * $t)))   # máscara AND vazia (o alfa já define a transparência)
        $bw.Flush()
    }
    $bmp.Dispose()
    ,$ms.ToArray()
}

$fs = [System.IO.File]::Create($saida)
$w = New-Object System.IO.BinaryWriter $fs
$w.Write([uint16]0); $w.Write([uint16]1); $w.Write([uint16]$tamanhos.Count)
$offset = 6 + 16 * $tamanhos.Count
for ($i = 0; $i -lt $tamanhos.Count; $i++) {
    $t = $tamanhos[$i]
    $b = if ($t -ge 256) { 0 } else { $t }
    $w.Write([byte]$b); $w.Write([byte]$b); $w.Write([byte]0); $w.Write([byte]0)
    $w.Write([uint16]1); $w.Write([uint16]32)
    $w.Write([uint32]$pngs[$i].Length); $w.Write([uint32]$offset)
    $offset += $pngs[$i].Length
}
foreach ($p in $pngs) { $w.Write($p) }
$w.Close()

# Prévia em PNG (256 px) para conferir
$previa = Join-Path $PSScriptRoot '..\recursos\icone-256.png'
[System.IO.File]::WriteAllBytes($previa, $pngs[-1])
Write-Host "Icone gerado: $saida"
