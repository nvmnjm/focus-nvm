# Minimal static server for local testing of the Rain Pomodoro PWA.
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File tools\serve.ps1 -Port 8765
param([int]$Port = 8765, [string]$Root = (Split-Path -Parent $PSScriptRoot))
$Root = (Resolve-Path $Root).Path
$listener = New-Object System.Net.HttpListener
$listener.Prefixes.Add("http://localhost:$Port/")
$listener.Start()
Write-Host "Serving $Root at http://localhost:$Port/"
$mime = @{
  '.html' = 'text/html; charset=utf-8'; '.js' = 'text/javascript; charset=utf-8'; '.webmanifest' = 'application/manifest+json';
  '.json' = 'application/json'; '.png' = 'image/png'; '.wav' = 'audio/wav'; '.css' = 'text/css'; '.svg' = 'image/svg+xml'; '.md' = 'text/markdown'
}
while ($listener.IsListening) {
  $ctx = $listener.GetContext()
  try {
    $path = [Uri]::UnescapeDataString($ctx.Request.Url.AbsolutePath)
    if ($path -eq '/') { $path = '/index.html' }
    $file = Join-Path $Root ($path.TrimStart('/') -replace '/', '\')
    if ((Test-Path $file -PathType Leaf) -and $file.StartsWith($Root)) {
      $bytes = [IO.File]::ReadAllBytes($file)
      $ext = [IO.Path]::GetExtension($file).ToLower()
      if ($mime.ContainsKey($ext)) { $ctx.Response.ContentType = $mime[$ext] } else { $ctx.Response.ContentType = 'application/octet-stream' }
      $ctx.Response.Headers['Cache-Control'] = 'no-cache'
      $ctx.Response.Headers['Accept-Ranges'] = 'bytes'
      $range = $ctx.Request.Headers['Range']
      $size = $bytes.Length
      if ($range -and $range -match 'bytes=(\d*)-(\d*)') {
        if ($Matches[1]) { $start = [int64]$Matches[1] } else { $start = 0 }
        if ($Matches[2]) { $end = [int64]$Matches[2] } else { $end = $size - 1 }
        if ($end -ge $size) { $end = $size - 1 }
        $ctx.Response.StatusCode = 206
        $ctx.Response.Headers['Content-Range'] = "bytes $start-$end/$size"
        $len = $end - $start + 1
        $ctx.Response.ContentLength64 = $len
        $ctx.Response.OutputStream.Write($bytes, $start, $len)
      } else {
        $ctx.Response.ContentLength64 = $size
        $ctx.Response.OutputStream.Write($bytes, 0, $size)
      }
      Write-Host ("{0} {1} {2}" -f $ctx.Response.StatusCode, $ctx.Request.HttpMethod, $path)
    } else {
      $ctx.Response.StatusCode = 404
      $b = [Text.Encoding]::UTF8.GetBytes('Not found'); $ctx.Response.OutputStream.Write($b, 0, $b.Length)
      Write-Host ("404 {0} {1}" -f $ctx.Request.HttpMethod, $path)
    }
  } catch { Write-Host ("error: " + $_.Exception.Message) } finally { try { $ctx.Response.Close() } catch { } }
}
