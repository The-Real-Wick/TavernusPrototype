$ErrorActionPreference = "Stop"

Write-Host "Installing Python packages for Tavernus virtual camera bridge..."
$python = Get-Command py -ErrorAction SilentlyContinue
if ($python) {
  $pythonCommand = "py"
  $pythonArgs = @("-3")
} else {
  $python = Get-Command python -ErrorAction Stop
  $pythonCommand = "python"
  $pythonArgs = @()
}

& $pythonCommand @pythonArgs -m pip install --upgrade pip
& $pythonCommand @pythonArgs -m pip install pyvirtualcam numpy

Write-Host ""
Write-Host "Now install a Windows virtual camera backend if you do not already have one:"
Write-Host "  - OBS Studio with OBS Virtual Camera, or"
Write-Host "  - UnityCapture"
Write-Host ""
Write-Host "After installing the backend, restart Discord/OBS/browser apps, open Tavernus, and click Start Virtual Camera."
