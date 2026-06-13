# This script copies the ERPSystemLocalDev certificate to the Local Machine Trusted Root and Trusted Publishers stores.
# It must be run as Administrator.

$thumbprint = "36E66EF3D0CDB409417DF938AD919633001EF799"
$cert = Get-Item -Path "Cert:\CurrentUser\Root\$thumbprint" -ErrorAction SilentlyContinue
if (-not $cert) {
    $cert = Get-Item -Path "Cert:\CurrentUser\My\$thumbprint" -ErrorAction SilentlyContinue
}

if (-not $cert) {
    Write-Error "Certificate ERPSystemLocalDev not found in CurrentUser stores. Please build the project first."
    exit
}

Write-Host "Found certificate CN=ERPSystemLocalDev. Importing into LocalMachine stores..."

try {
    $rootStore = New-Object System.Security.Cryptography.X509Certificates.X509Store("Root", "LocalMachine")
    $rootStore.Open("ReadWrite")
    $rootStore.Add($cert)
    $rootStore.Close()
    Write-Host "Successfully added to LocalMachine Root Store."
} catch {
    Write-Error "Failed to add to LocalMachine Root Store. Are you running as Administrator?"
}

try {
    $pubStore = New-Object System.Security.Cryptography.X509Certificates.X509Store("TrustedPublisher", "LocalMachine")
    $pubStore.Open("ReadWrite")
    $pubStore.Add($cert)
    $pubStore.Close()
    Write-Host "Successfully added to LocalMachine TrustedPublisher Store."
} catch {
    Write-Error "Failed to add to LocalMachine TrustedPublisher Store. Are you running as Administrator?"
}
