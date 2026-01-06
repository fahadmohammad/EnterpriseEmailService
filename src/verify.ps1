$apiUrl = "http://localhost:5000"

Write-Host "Waiting for API to start..."
$retries = 30
while ($retries -gt 0) {
    try {
        $response = Invoke-WebRequest -Uri "$apiUrl/swagger/index.html" -Method Head -UseBasicParsing -ErrorAction Stop
        if ($response.StatusCode -eq 200) {
            Write-Host "API is up!"
            break
        }
    }
    catch {
        Start-Sleep -Seconds 2
        $retries--
    }
}

if ($retries -eq 0) {
    Write-Error "API failed to start."
    exit 1
}

Write-Host "Sending Email Request..."
$body = @{
    to      = "fahadmo0hammad@gmail.com"
    subject = "Test Email from Verification Script"
    body    = "<h1>Hello!</h1><p>This is a test.</p>"
} | ConvertTo-Json

try {
    $response = Invoke-RestMethod -Uri "$apiUrl/v1/email/send" -Method Post -Body $body -ContentType "application/json"
    Write-Host "Response: $($response | ConvertTo-Json)"
    
    if ($response.status -eq "Queued") {
        Write-Host "SUCCESS: Email Queued."
    }
    else {
        Write-Error "FAILED: Email not queued."
        exit 1
    }
}
catch {
    Write-Error "Request Failed: $_"
    exit 1
}

Write-Host "Verification Complete."
