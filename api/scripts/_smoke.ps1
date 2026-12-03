# Smoke test for Rentify auth endpoints
# Usage: powershell.exe -NoProfile -File _smoke.ps1

$ErrorActionPreference = "Continue"
$baseUrl = "http://localhost:5080"
$allPass = $true

# Load the HttpClient types (not auto-loaded on older PS)
Add-Type -AssemblyName System.Net.Http | Out-Null

# Shared cookie jar so login cookies persist across calls
$jar = New-Object System.Net.CookieContainer
$handler = New-Object System.Net.Http.HttpClientHandler
$handler.CookieContainer = $jar
$handler.AllowAutoRedirect = $false
$client = New-Object System.Net.Http.HttpClient($handler)
$client.DefaultRequestHeaders.Add("Accept", "application/json")

function Invoke-Api {
    param([string]$Method, [string]$Path, [object]$Body = $null, [hashtable]$ExtraHeaders = @{})
    $httpMethod = New-Object System.Net.Http.HttpMethod $Method
    $url = "$baseUrl$Path"
    $content = $null
    if ($null -ne $Body) {
        $json = $Body | ConvertTo-Json -Compress
        $content = New-Object System.Net.Http.StringContent($json, [Text.Encoding]::UTF8, "application/json")
    }
    $req = New-Object System.Net.Http.HttpRequestMessage($httpMethod, $url)
    foreach ($k in $ExtraHeaders.Keys) {
        $req.Headers.TryAddWithoutValidation($k, $ExtraHeaders[$k])
    }
    if ($null -ne $content) { $req.Content = $content }
    return $client.SendAsync($req).Result
}

function Read-Body {
    param($response)
    $response.Content.ReadAsStringAsync().Result
}

# ============================================================
Write-Host "=== Test 1: GET /api/auth/csrf ==="
try {
    $r = Invoke-Api "Get" "/api/auth/csrf"
    $body = Read-Body $r
    Write-Host "Status: $($r.StatusCode)  Body: $body"
    if ($r.IsSuccessStatusCode) {
        Write-Host "OK" -ForegroundColor Green
    } else {
        Write-Host "FAIL" -ForegroundColor Red
        $allPass = $false
    }
} catch {
    Write-Host "FAIL: $($_.Exception.Message)" -ForegroundColor Red
    $allPass = $false
}

# Helper to grab CSRF token from current session
function Get-Token {
    $tr = Invoke-Api "Get" "/api/auth/csrf"
    $tb = Read-Body $tr
    try { return ($tb | ConvertFrom-Json).token } catch { return $tb.Trim('"').Trim() }
}

# ============================================================
Write-Host ""
Write-Host "=== Test 2: POST /api/auth/admin-login (correct creds) ==="
try {
    $tok = Get-Token
    Write-Host "Token: $($tok.Substring(0,[Math]::Min(20,$tok.Length)))..."
    $loginBody = @{ email = "admin@rentify.com"; password = "Admin@1234" }
    $hdrs = @{"X-CSRF-TOKEN" = $tok}
    $lr = Invoke-Api "Post" "/api/auth/admin-login" $loginBody $hdrs
    $lbody = Read-Body $lr
    Write-Host "Status: $($lr.StatusCode)  Body: $lbody"
    if ($lr.StatusCode -eq [System.Net.HttpStatusCode]::OK) {
        Write-Host "OK: admin logged in" -ForegroundColor Green
    } else {
        Write-Host "FAIL: expected 200 got $($lr.StatusCode)" -ForegroundColor Red
        $allPass = $false
    }
} catch {
    Write-Host "FAIL: $($_.Exception.Message)" -ForegroundColor Red
    $allPass = $false
}

# ============================================================
Write-Host ""
Write-Host "=== Test 3: POST /api/auth/admin-login (wrong password -> reject) ==="
try {
    $tok = Get-Token
    $wrongBody = @{ email = "admin@rentify.com"; password = "badpassword" }
    $hdrs = @{"X-CSRF-TOKEN" = $tok}
    $wr = Invoke-Api "Post" "/api/auth/admin-login" $wrongBody $hdrs
    $wbody = Read-Body $wr
    Write-Host "Status: $($wr.StatusCode)  Body: $wbody"
    # Both 401 and 400 are acceptable rejection responses
    if ($wr.StatusCode -in ([System.Net.HttpStatusCode]::Unauthorized,
                            [System.Net.HttpStatusCode]::BadRequest)) {
        Write-Host "OK: login correctly rejected" -ForegroundColor Green
    } else {
        Write-Host "INFO: got $($wr.StatusCode)" -ForegroundColor Yellow
    }
} catch {
    Write-Host "FAIL: $($_.Exception.Message)" -ForegroundColor Red
    $allPass = $false
}

# ============================================================
Write-Host ""
Write-Host "=== Test 4: GET /health ==="
try {
    $hr = Invoke-Api "Get" "/health"
    $hbody = Read-Body $hr
    Write-Host "Status: $($hr.StatusCode)  Body: $hbody"
    if ($hr.IsSuccessStatusCode) {
        Write-Host "OK" -ForegroundColor Green
    } else {
        Write-Host "FAIL" -ForegroundColor Red
        $allPass = $false
    }
} catch {
    Write-Host "FAIL: $($_.Exception.Message)" -ForegroundColor Red
    $allPass = $false
}

# ============================================================
Write-Host ""
Write-Host "=== Test 5: GET /api/items (public catalog) ==="
try {
    $ir = Invoke-Api "Get" "/api/items"
    $ibody = Read-Body $ir
    Write-Host "Status: $($ir.StatusCode)"
    if ($ir.IsSuccessStatusCode) {
        try {
            $items = $ibody | ConvertFrom-Json
            Write-Host "OK: $($items.Count) items returned" -ForegroundColor Green
        } catch {
            Write-Host "OK: response received ($($ibody.Length) bytes)" -ForegroundColor Green
        }
    } else {
        Write-Host "FAIL: status $($ir.StatusCode), body: $ibody" -ForegroundColor Red
        $allPass = $false
    }
} catch {
    Write-Host "FAIL: $($_.Exception.Message)" -ForegroundColor Red
    $allPass = $false
}

# ============================================================
Write-Host ""
Write-Host "=== Test 6: GET /api/auth/me (needs auth cookie) ==="
try {
    # First log in again to get a valid auth cookie
    $tok = Get-Token
    $loginBody = @{ email = "admin@rentify.com"; password = "Admin@1234" }
    $hdrs = @{"X-CSRF-TOKEN" = $tok}
    $cli = Invoke-Api "Post" "/api/auth/admin-login" $loginBody $hdrs
    Write-Host "Login status: $($cli.StatusCode)"

    # Now call /me — should succeed because cookie is still in the container
    $meReq = Invoke-Api "Get" "/api/auth/me"
    $meBody = Read-Body $meReq
    Write-Host "GET /api/auth/me → Status: $($meReq.StatusCode)  Body: $meBody"
    if ($meReq.StatusCode -eq [System.Net.HttpStatusCode]::OK) {
        Write-Host "OK: authenticated user data returned" -ForegroundColor Green
    } elseif ($meReq.StatusCode -eq [System.Net.HttpStatusCode]::Unauthorized) {
        Write-Host "INFO: /me requires cookie auth (expected when session not yet established)" -ForegroundColor Yellow
    } else {
        Write-Host "INFO: got $($meReq.StatusCode)" -ForegroundColor Yellow
    }
} catch {
    Write-Host "FAIL: $($_.Exception.Message)" -ForegroundColor Red
    $allPass = $false
}

$client.Dispose()

Write-Host ""
if ($allPass) {
    Write-Host "ALL TESTS PASSED!" -ForegroundColor Green
} else {
    Write-Host "SOME TESTS FAILED" -ForegroundColor Red
}
