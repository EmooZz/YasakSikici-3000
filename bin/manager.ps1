param(
    [ValidateSet(
        "Menu", "Install", "Uninstall", "Pause", "Resume", "Restart",
        "Diagnose", "ProbeUrl", "Benchmark", "ApplyStrategy",
        "SyncDns", "SetDns", "FlushDns", "ToggleNetSync",
        "AddExclusion", "ResetWinDivert", "ExportReport", "SetOption"
    )]
    [string]$Action = "Menu",
    [string]$DnsProvider = "",
    [string]$Strategy = "",
    [string]$Url = "",
    [string]$OptionName = "",
    [string]$OptionValue = "",
    [switch]$NoPause
)

[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$OutputEncoding = [System.Text.Encoding]::UTF8
$ErrorActionPreference = "Continue"
try { $Host.UI.RawUI.WindowTitle = "YasakSikici 3000" } catch {}

$ScriptBin   = Split-Path -Parent $PSCommandPath
$AppRoot     = Split-Path -Parent $ScriptBin
$LogsDir     = Join-Path $AppRoot "logs"
$LogFile     = Join-Path $LogsDir "yasaksikici.log"
$ProgramSafe = "C:\ProgramData\Zapret2-Portable\bin"
$TaskName    = "Zapret2-NetSync"
$ExitCode    = 0

$ReadOnlyActions = @("Diagnose", "ProbeUrl", "ExportReport")

$isAdmin = ([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)
if (-not $isAdmin -and ($ReadOnlyActions -notcontains $Action)) {
    Write-Host "[!] Yönetici izni isteniyor..." -ForegroundColor Yellow
    $argParts = @(
        "/c",
        "chcp 65001 >nul & title YasakSikici 3000 & color 0F & powershell -NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Action $Action"
    )
    $argLine = $argParts -join " "
    if ($DnsProvider) { $argLine += " -DnsProvider `"$DnsProvider`"" }
    if ($Strategy)    { $argLine += " -Strategy `"$Strategy`"" }
    if ($Url)         { $argLine += " -Url `"$Url`"" }
    if ($OptionName)  { $argLine += " -OptionName `"$OptionName`" -OptionValue `"$OptionValue`"" }
    if ($NoPause)     { $argLine += " -NoPause" }
    Start-Process -FilePath "cmd.exe" -ArgumentList $argLine -Verb RunAs
    exit 0
}

$DnsProviders = [ordered]@{
    "Cloudflare" = @{
        Label = "Cloudflare (1.1.1.1)"
        V4    = @("1.1.1.1", "1.0.0.1")
        V6    = @("2606:4700:4700::1111", "2606:4700:4700::1001")
        Doh   = "https://cloudflare-dns.com/dns-query"
    }
    "Google" = @{
        Label = "Google (8.8.8.8)"
        V4    = @("8.8.8.8", "8.8.4.4")
        V6    = @("2001:4860:4860::8888", "2001:4860:4860::8844")
        Doh   = "https://dns.google/dns-query"
    }
    "Quad9" = @{
        Label = "Quad9 (9.9.9.9)"
        V4    = @("9.9.9.9", "149.112.112.112")
        V6    = @("2620:fe::fe", "2620:fe::9")
        Doh   = "https://dns.quad9.net/dns-query"
    }
    "AdGuard" = @{
        Label = "AdGuard Reklamsız (94.140.14.14)"
        V4    = @("94.140.14.14", "94.140.15.15")
        V6    = @("2a10:50c0::ad1:ff", "2a10:50c0::ad2:ff")
        Doh   = "https://dns.adguard-dns.com/dns-query"
    }
}

$Strategies = @(
    @{
        Name = "Yöntem 1"
        Desc = "MultiDisorder Hızlı (pos=2, seqovl=1)"
        Tls  = "--payload=tls_client_hello --lua-desync=multidisorder:pos=2:seqovl=1"
    },
    @{
        Name = "Yöntem 2"
        Desc = "MultiDisorder MidSLD (pos=1,midsld)"
        Tls  = "--payload=tls_client_hello --lua-desync=multidisorder:pos=1,midsld:seqovl=1"
    },
    @{
        Name = "Yöntem 3"
        Desc = "MultiSplit + Fake TLS (TTL=5)"
        Tls  = "--payload=tls_client_hello --lua-desync=multisplit:blob=fake_default_tls:ip_ttl=5:ip6_ttl=5:pos=2:nodrop:repeats=1"
    },
    @{
        Name = "Yöntem 4"
        Desc = "FakedSplit AutoTTL (midsld)"
        Tls  = "--payload=tls_client_hello --lua-desync=fakedsplit:pos=midsld:ip_autottl=2,3-20:ip6_autottl=2,3-20"
    },
    @{
        Name = "Yöntem 5"
        Desc = "FakedDisorder BadSum (midsld)"
        Tls  = "--payload=tls_client_hello --lua-desync=fakeddisorder:pos=midsld:badsum"
    },
    @{
        Name = "Yöntem 6"
        Desc = "Fake Zero Payload (TTL=5)"
        Tls  = "--payload=tls_client_hello --lua-desync=fake:blob=0x00000000:ip_ttl=5:ip6_ttl=5:repeats=1"
    },
    @{
        Name = "Yöntem 7"
        Desc = "OOB Urgent Pointer (urp=b)"
        Tls  = "--in-range=-s1 --lua-desync=oob:urp=b"
    }
)

function Write-AppLog([string]$Message, [string]$Level = "INFO") {
    try {
        if (-not (Test-Path $LogsDir)) {
            New-Item -ItemType Directory -Path $LogsDir -Force | Out-Null
        }
        if (Test-Path $LogFile) {
            $fi = Get-Item $LogFile -ErrorAction SilentlyContinue
            if ($fi -and $fi.Length -gt 1048576) {
                $oldLog = Join-Path $LogsDir "yasaksikici.log.old"
                Move-Item -Path $LogFile -Destination $oldLog -Force -ErrorAction SilentlyContinue
            }
        }
        $ts = Get-Date -Format "yyyy-MM-dd HH:mm:ss"
        $line = "[$ts] [$Level] $Message"
        [System.IO.File]::AppendAllText($LogFile, $line + [Environment]::NewLine, [System.Text.Encoding]::UTF8)
    } catch {}
}

function Out-Line([string]$Text, [string]$Color = "Gray", [string]$LogLevel = "") {
    Write-Host $Text -ForegroundColor $Color
    if ($LogLevel) {
        Write-AppLog $Text $LogLevel
    }
}

function Normalize-StrategyName([string]$Name) {
    if (-not $Name) { return "" }
    $n = $Name.Trim()
    if ($n -match "^Y[oö]ntem\s*(\d+)$") {
        return "Yöntem $($Matches[1])"
    }
    return $n
}

function Get-StrategyByName([string]$Name) {
    $norm = Normalize-StrategyName $Name
    foreach ($s in $Strategies) {
        if ($s.Name -eq $norm) { return $s }
    }
    return $null
}

function Get-SafeBinDir([switch]$SyncFiles) {
    if ($ScriptBin -eq $ProgramSafe) { return $ProgramSafe }

    $isUnsafePath = ($ScriptBin -match "\\Downloads\\|\\Indirilenler\\|\\Temp\\|\\AppData\\Local\\Temp\\") -or
                    ($ScriptBin -match "\s") -or
                    ($ScriptBin -match "[^\x20-\x7E]")
    if ($isUnsafePath) {
        if ($SyncFiles -or -not (Test-Path (Join-Path $ProgramSafe "winws.exe"))) {
            New-Item -ItemType Directory -Path $ProgramSafe -Force | Out-Null
            Copy-Item -Path "$ScriptBin\*" -Destination $ProgramSafe -Recurse -Force -ErrorAction SilentlyContinue
        }
        return $ProgramSafe
    }
    return $ScriptBin
}

function Get-ConfigPath([string]$BinDir) {
    return (Join-Path $BinDir "config.json")
}

function Get-AppConfig([string]$BinDir) {
    $cfgPath = Get-ConfigPath $BinDir
    $default = [ordered]@{
        DnsProvider    = "Cloudflare"
        ActiveStrategy = ""
        Ipv6Filter     = $false
        QuicBypass     = $true
    }
    if (Test-Path $cfgPath) {
        try {
            $rawText = [System.IO.File]::ReadAllText($cfgPath, [System.Text.Encoding]::UTF8)
            $raw = $rawText | ConvertFrom-Json
            if ($raw.DnsProvider -and $DnsProviders.Contains([string]$raw.DnsProvider)) {
                $default.DnsProvider = [string]$raw.DnsProvider
            }
            if ($null -ne $raw.ActiveStrategy) {
                $default.ActiveStrategy = Normalize-StrategyName ([string]$raw.ActiveStrategy)
            }
            if ($null -ne $raw.Ipv6Filter) {
                $default.Ipv6Filter = [bool]$raw.Ipv6Filter
            }
            if ($null -ne $raw.QuicBypass) {
                $default.QuicBypass = [bool]$raw.QuicBypass
            }
        } catch {
            Write-AppLog "config.json okunamadı, varsayılanlar kullanılıyor: $($_.Exception.Message)" "WARN"
        }
    }
    return $default
}

function Save-AppConfig([string]$BinDir, $Config) {
    $cfgPath = Get-ConfigPath $BinDir
    $tmpPath = "$cfgPath.tmp"
    $json = $Config | ConvertTo-Json -Depth 4
    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($tmpPath, $json + [Environment]::NewLine, $utf8NoBom)
    Move-Item -Path $tmpPath -Destination $cfgPath -Force
}

function Stop-AllDpiServices {
    foreach ($proc in @("winws", "winws2", "goodbyedpi")) {
        Stop-Process -Name $proc -Force -ErrorAction SilentlyContinue
    }
    foreach ($svc in @("zapret", "zapret2", "GoodbyeDPI", "WinDivert", "WinDivert14", "monkey")) {
        sc.exe stop $svc 2>$null | Out-Null
        sc.exe delete $svc 2>$null | Out-Null
    }

    for ($i = 0; $i -lt 20; $i++) {
        $wd = sc.exe query WinDivert 2>$null | Out-String
        $z2 = sc.exe query zapret2 2>$null | Out-String
        $wdDone = ($wd -notmatch "RUNNING|STOP_PENDING")
        $z2Done = ($z2 -notmatch "RUNNING|STOP_PENDING|DELETE_PENDING")
        if ($wdDone -and $z2Done) { break }
        Start-Sleep -Milliseconds 250
    }
}

function Get-TargetAdapters {
    $adapters = @(Get-NetAdapter -Physical -ErrorAction SilentlyContinue | Where-Object { $_.Status -ne "Not Present" })
    if ($adapters.Count -eq 0) {
        $adapters = @(Get-NetAdapter -ErrorAction SilentlyContinue | Where-Object { $_.HardwareInterface -eq $true -and $_.Status -ne "Not Present" })
    }
    return $adapters
}

function Set-UniversalDns([string]$ProviderName = "Cloudflare", [switch]$Silent) {
    if (-not $DnsProviders.Contains($ProviderName)) { $ProviderName = "Cloudflare" }
    $prov = $DnsProviders[$ProviderName]
    $adapters = @(Get-TargetAdapters)

    if ($adapters.Count -eq 0) {
        if (-not $Silent) { Out-Line "[UYARI] Ayarlanacak fiziksel ağ adaptörü bulunamadı." "Yellow" "WARN" }
        return $false
    }

    $v4Applied = 0
    $v6Applied = 0
    foreach ($nic in $adapters) {
        try {
            Set-DnsClientServerAddress -InterfaceIndex $nic.ifIndex -ServerAddresses $prov.V4 -ErrorAction Stop
            $v4Applied++
        } catch {
            Write-AppLog "IPv4 DNS hatası ($($nic.Name)): $($_.Exception.Message)" "WARN"
        }

        $v6Bind = Get-NetAdapterBinding -Name $nic.Name -ComponentID ms_tcpip6 -ErrorAction SilentlyContinue
        if ($v6Bind -and $v6Bind.Enabled) {
            try {
                Set-DnsClientServerAddress -InterfaceIndex $nic.ifIndex -ServerAddresses $prov.V6 -ErrorAction Stop
                $v6Applied++
            } catch {
                Write-AppLog "IPv6 DNS atlandı ($($nic.Name)): $($_.Exception.Message)" "INFO"
            }
        }
    }

    $dohOk = 0
    $build = [Environment]::OSVersion.Version.Build
    if ($build -ge 22000) {
        foreach ($ip in ($prov.V4 + $prov.V6)) {
            try {
                Set-DnsClientDohServerAddress -ServerAddress $ip -DohTemplate $prov.Doh -AllowFallbackToUdp $false -AutoUpgrade $true -ErrorAction Stop
                $dohOk++
            } catch {
                try {
                    Add-DnsClientDohServerAddress -ServerAddress $ip -DohTemplate $prov.Doh -AllowFallbackToUdp $false -AutoUpgrade $true -ErrorAction Stop
                    $dohOk++
                } catch {
                    Write-AppLog "DoH kaydı başarısız ($ip): $($_.Exception.Message)" "WARN"
                }
            }
        }
        if (-not $Silent) {
            Out-Line "[OK] $ProviderName şifreli DNS ayarlandı (Adaptör IPv4: $v4Applied, IPv6: $v6Applied, DoH kuralı: $dohOk)." "Green" "INFO"
        }
    } else {
        if (-not $Silent) {
            Out-Line "[OK] $ProviderName DNS ayarlandı (Adaptör IPv4: $v4Applied, IPv6: $v6Applied)." "Green" "INFO"
            Out-Line "[i] Windows 10 kullanıyorsanız tarayıcı ayarlarından Güvenli DNS (DoH) seçeneğini açın." "Yellow"
        }
    }

    Clear-DnsClientCache -ErrorAction SilentlyContinue
    return ($v4Applied -gt 0)
}

function Reset-DnsToDhcp {
    $count = 0
    foreach ($nic in (Get-TargetAdapters)) {
        try {
            Set-DnsClientServerAddress -InterfaceIndex $nic.ifIndex -ResetServerAddresses -ErrorAction Stop
            $count++
        } catch {}
    }
    Clear-DnsClientCache -ErrorAction SilentlyContinue
    Out-Line "[OK] Ağ ve DNS ayarları varsayılana (DHCP) döndürüldü ($count adaptör)." "Green" "INFO"
}

function Test-NetSyncTask {
    return (Test-Path "$env:windir\System32\Tasks\$TaskName")
}

function Enable-NetSyncTask([string]$BinDir) {
    $mgr = Join-Path $BinDir "manager.ps1"
    $psExe = "$env:SystemRoot\System32\WindowsPowerShell\v1.0\powershell.exe"
    $xml = @"
<?xml version="1.0" encoding="UTF-16"?>
<Task version="1.2" xmlns="http://schemas.microsoft.com/windows/2004/02/mit/task">
  <Triggers>
    <EventTrigger>
      <Enabled>true</Enabled>
      <Subscription>&lt;QueryList&gt;&lt;Query Id="0" Path="Microsoft-Windows-NetworkProfile/Operational"&gt;&lt;Select Path="Microsoft-Windows-NetworkProfile/Operational"&gt;*[System[Provider[@Name='Microsoft-Windows-NetworkProfile'] and EventID=10000]]&lt;/Select&gt;&lt;/Query&gt;&lt;/QueryList&gt;</Subscription>
    </EventTrigger>
  </Triggers>
  <Principals>
    <Principal id="Author">
      <UserId>S-1-5-18</UserId>
      <RunLevel>HighestAvailable</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>true</StartWhenAvailable>
    <ExecutionTimeLimit>PT1M</ExecutionTimeLimit>
    <Enabled>true</Enabled>
  </Settings>
  <Actions Context="Author">
    <Exec>
      <Command>$psExe</Command>
      <Arguments>-WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -File "$mgr" -Action SyncDns -NoPause</Arguments>
    </Exec>
  </Actions>
</Task>
"@
    $tmpXml = Join-Path $env:TEMP "z2_netsync.xml"
    Set-Content -Path $tmpXml -Value $xml -Encoding Unicode
    schtasks.exe /Create /TN $TaskName /XML $tmpXml /F 2>$null | Out-Null
    $ok = ($LASTEXITCODE -eq 0) -and (Test-NetSyncTask)
    Remove-Item $tmpXml -Force -ErrorAction SilentlyContinue
    return $ok
}

function Disable-NetSyncTask {
    if (Test-NetSyncTask) {
        schtasks.exe /Delete /TN $TaskName /F 2>$null | Out-Null
    }
}

function Parse-Ms([string]$SecText) {
    if (-not $SecText) { return 0 }
    $norm = $SecText.Replace(",", ".")
    $val = 0.0
    if ([double]::TryParse($norm, [System.Globalization.NumberStyles]::Float, [System.Globalization.CultureInfo]::InvariantCulture, [ref]$val)) {
        return [int][math]::Round($val * 1000)
    }
    return 0
}

function Get-CurlDiagnosis([int]$CurlExit, [string]$HttpCode) {
    if ($HttpCode -match "^[23]\d\d$") { return "Erişim açık" }
    if ($HttpCode -eq "403") { return "HTTP 403 (Bot/WAF yanıtı, TLS geçti)" }
    if ($HttpCode -eq "429") { return "HTTP 429 (Hız sınırı, TLS geçti)" }
    if ($HttpCode -match "^[45]\d\d$") { return "HTTP $HttpCode yanıtı" }

    switch ($CurlExit) {
        6  { return "DNS çözülemedi (DNS/DoH kontrol et)" }
        7  { return "Bağlantı reddedildi (TCP engeli)" }
        28 { return "Zaman aşımı (DPI drop / yavaş yanıt)" }
        35 { return "TLS el sıkışma hatası (DPI engeli)" }
        52 { return "Boş yanıt (Sunucu/DPI bağlantıyı kesti)" }
        56 { return "Bağlantı sıfırlandı (DPI RST)" }
        60 { return "SSL sertifika hatası (Proxy/MITM)" }
        default { return "Erişilemiyor (curl=$CurlExit)" }
    }
}

function Test-HttpProbe([string]$TargetUrl, [int]$TimeoutSec = 5) {
    $fmt = "%{http_code}|%{time_namelookup}|%{time_connect}|%{time_appconnect}|%{time_total}|%{remote_ip}"
    $raw = & curl.exe -s -o NUL -w $fmt --max-time $TimeoutSec --connect-timeout $TimeoutSec $TargetUrl 2>$null
    $curlExit = $LASTEXITCODE

    if ($raw -and $raw -match "^(\d{3})\|([^|]*)\|([^|]*)\|([^|]*)\|([^|]*)\|(.*)$") {
        $code  = $Matches[1]
        $dnsMs = Parse-Ms $Matches[2]
        $tcpMs = Parse-Ms $Matches[3]
        $tlsMs = Parse-Ms $Matches[4]
        $totMs = Parse-Ms $Matches[5]
        $ip    = $Matches[6].Trim()

        $ok = ($code -match "^[23]\d\d$") -or ($code -eq "403") -or ($code -eq "429")
        $diag = Get-CurlDiagnosis $curlExit $code

        return @{
            Ok       = $ok
            Code     = $code
            DnsMs    = $dnsMs
            TcpMs    = $tcpMs
            TlsMs    = $tlsMs
            Ms       = $totMs
            Ip       = $ip
            CurlExit = $curlExit
            Diag     = $diag
        }
    }

    return @{
        Ok       = $false
        Code     = "000"
        DnsMs    = 0
        TcpMs    = 0
        TlsMs    = 0
        Ms       = 0
        Ip       = ""
        CurlExit = $curlExit
        Diag     = (Get-CurlDiagnosis $curlExit "000")
    }
}

function Format-ProbeText($Probe) {
    if ($Probe.Ok) {
        return "Açık (HTTP $($Probe.Code) | DNS:$($Probe.DnsMs)ms TLS:$($Probe.TlsMs)ms Toplam:$($Probe.Ms)ms)"
    }
    return "Engelli/Hata — $($Probe.Diag)"
}

function Emit-ProbeRecord([string]$Label, $Probe) {
    $state = if ($Probe.Ok) { "OK" } else { "FAIL" }
    Write-Host "[PROBE] $Label|$($Probe.Code)|$($Probe.DnsMs)|$($Probe.TcpMs)|$($Probe.TlsMs)|$($Probe.Ms)|$($Probe.Ip)|$state|$($Probe.Diag)"
}

function Test-RequiredFiles([string]$BinDir) {
    $required = @(
        "winws.exe",
        "WinDivert.dll",
        "WinDivert64.sys",
        "cygwin1.dll",
        "splitwire-exclude.txt",
        "lua\zapret-lib.lua",
        "lua\zapret-antidpi.lua",
        "lua\zapret-auto.lua"
    )
    $missing = @()
    foreach ($rel in $required) {
        if (-not (Test-Path (Join-Path $BinDir $rel))) {
            $missing += $rel
        }
    }
    return $missing
}

function Install-Zapret2Strategy([string]$BinDir, [string]$TlsArgs, $Config) {
    $exe     = Join-Path $BinDir "winws.exe"
    $exc     = Join-Path $BinDir "splitwire-exclude.txt"
    $luaLib  = Join-Path $BinDir "lua\zapret-lib.lua"
    $luaAnti = Join-Path $BinDir "lua\zapret-antidpi.lua"
    $luaAuto = Join-Path $BinDir "lua\zapret-auto.lua"

    $l3 = if ($Config -and $Config.Ipv6Filter) { "ipv4,ipv6" } else { "ipv4" }
    $udpPart = if (-not $Config -or $Config.QuicBypass) { "--wf-udp-out=443 " } else { "" }
    $quicPart = if (-not $Config -or $Config.QuicBypass) {
        " --new --hostlist-exclude=$exc --payload=quic_initial --lua-desync=fake:blob=fake_default_quic:repeats=6"
    } else {
        ""
    }

    $fullArgs = "--wf-l3=$l3 --wf-tcp-out=80,443 $udpPart--lua-init=@$luaLib --lua-init=@$luaAnti --lua-init=@$luaAuto --hostlist-exclude=$exc $TlsArgs$quicPart"

    sc.exe create zapret2 binPath= "`"$exe`" $fullArgs" DisplayName= "Zapret2" start= delayed-auto depend= Tcpip/Dnscache/NlaSvc 2>$null | Out-Null
    if ($LASTEXITCODE -ne 0) {
        Write-AppLog "sc.exe create zapret2 başarısız (exit=$LASTEXITCODE)" "ERROR"
        return $false
    }

    sc.exe description zapret2 "YasakSikici 3000 - Zapret2 DPI bypass servisi" 2>$null | Out-Null
    sc.exe failure zapret2 reset= 86400 actions= restart/5000/restart/5000/restart/5000 2>$null | Out-Null
    sc.exe start zapret2 2>$null | Out-Null

    for ($i = 0; $i -lt 15; $i++) {
        Start-Sleep -Milliseconds 250
        $svc = Get-Service -Name "zapret2" -ErrorAction SilentlyContinue
        if ($svc -and $svc.Status -eq "Running") { return $true }
    }
    Write-AppLog "zapret2 servisi zamanında Running durumuna geçmedi." "ERROR"
    return $false
}

function Test-CoreTargetsFast {
    $dc = Test-HttpProbe "https://discord.com" 4
    if (-not $dc.Ok) { return @{ Passed = $false; Discord = $dc; Roblox = $null; Steam = $null; Conn = $null; FailReason = "Discord: $($dc.Diag)" } }

    $rb = Test-HttpProbe "https://www.roblox.com" 4
    if (-not $rb.Ok) { return @{ Passed = $false; Discord = $dc; Roblox = $rb; Steam = $null; Conn = $null; FailReason = "Roblox: $($rb.Diag)" } }

    $sm = Test-HttpProbe "https://store.steampowered.com" 4
    if (-not $sm.Ok) { return @{ Passed = $false; Discord = $dc; Roblox = $rb; Steam = $sm; Conn = $null; FailReason = "Steam: $($sm.Diag)" } }

    $nc = Test-HttpProbe "http://www.msftconnecttest.com/connecttest.txt" 4
    if (-not $nc.Ok) { return @{ Passed = $false; Discord = $dc; Roblox = $rb; Steam = $sm; Conn = $nc; FailReason = "Genel internet testi başarısız" } }

    $avgMs = [int][math]::Round(($dc.Ms + $rb.Ms + $sm.Ms) / 3.0)
    return @{ Passed = $true; Discord = $dc; Roblox = $rb; Steam = $sm; Conn = $nc; AvgMs = $avgMs; FailReason = "" }
}

function Invoke-UniversalInstall {
    Out-Line "`n=== Kurulum Başlatılıyor ===" "Cyan" "INFO"

    Out-Line "[1/4] Eski servisler temizleniyor..." "Gray"
    Stop-AllDpiServices

    $binDir = Get-SafeBinDir -SyncFiles
    $cfg = Get-AppConfig $ScriptBin
    $missing = @(Test-RequiredFiles $binDir)
    if ($missing.Count -gt 0) {
        Out-Line "[HATA] Eksik dosyalar: $($missing -join ', '). Antivirüs programınız dosyaları engellemiş olabilir." "Red" "ERROR"
        $script:ExitCode = 1
        return
    }

    Out-Line "[2/4] Şifreli DNS ayarlanıyor ($($cfg.DnsProvider))..." "Gray"
    Set-UniversalDns -ProviderName $cfg.DnsProvider | Out-Null

    $baseCheck = Test-HttpProbe "http://www.msftconnecttest.com/connecttest.txt" 4
    if (-not $baseCheck.Ok) {
        Out-Line "[UYARI] Şu an internet bağlantısı görünmüyor. Wi-Fi veya kablo bağlantısını kontrol edin." "Yellow" "WARN"
    }

    Out-Line "[3/4] İnternetiniz için en uygun yöntem deneniyor ($($Strategies.Count) strateji)..." "Gray"
    $winner = $null
    $winnerTest = $null
    $idx = 0

    foreach ($st in $Strategies) {
        Out-Line "  -> $($st.Name) [$($st.Desc)] deneniyor..." "DarkCyan"
        if ($idx -gt 0) { Stop-AllDpiServices }
        $idx++

        $started = Install-Zapret2Strategy -BinDir $binDir -TlsArgs $st.Tls -Config $cfg
        if (-not $started) {
            Out-Line "     Servis başlatılamadı, sonraki yönteme geçiliyor." "Yellow" "WARN"
            continue
        }

        $res = Test-CoreTargetsFast
        if ($res.Passed) {
            $winner = $st
            $winnerTest = $res
            Out-Line "  [OK] $($st.Name) başarılı! (Discord: $($res.Discord.Ms) ms, Roblox: $($res.Roblox.Ms) ms, Ortalama: $($res.AvgMs) ms)" "Green" "INFO"
            break
        } else {
            Out-Line "     Uyumlu değil ($($res.FailReason)), sonraki deneniyor..." "DarkYellow"
        }
    }

    Out-Line "[4/4] İşlem tamamlanıyor..." "Gray"
    if ($winner) {
        $cfg.ActiveStrategy = $winner.Name
        Save-AppConfig $ScriptBin $cfg
        if ($binDir -ne $ScriptBin) { Save-AppConfig $binDir $cfg }

        Out-Line "`n==========================================" "Green"
        Out-Line " Kurulum Başarılı! ($($winner.Name) - $($winner.Desc))" "Green" "INFO"
        Out-Line " Discord ($($winnerTest.Discord.Ms) ms), Roblox ($($winnerTest.Roblox.Ms) ms) ve Steam ($($winnerTest.Steam.Ms) ms) açık." "Green"
        Out-Line " Bilgisayar açıldığında otomatik başlar." "Green"
        Out-Line "==========================================" "Green"
    } else {
        $cfg.ActiveStrategy = $Strategies[0].Name
        Save-AppConfig $ScriptBin $cfg
        if ($binDir -ne $ScriptBin) { Save-AppConfig $binDir $cfg }

        Out-Line "`n[UYARI] Otomatik testte tam erişim sağlanamadı." "Red" "WARN"
        Out-Line "Olası nedenler:" "Yellow"
        Out-Line "  - Okul, yurt veya şirket ağı gibi kısıtlı bir ağda olabilirsiniz." "Yellow"
        Out-Line "  - Antivirüs programı WinDivert sürücüsünü engelliyor olabilir." "Yellow"
        Out-Line "  - Varsayılan ayar ($($Strategies[0].Name)) yüklendi; Tanı & Debug sekmesinden kontrol edebilirsiniz." "Yellow"
        Stop-AllDpiServices
        Install-Zapret2Strategy -BinDir $binDir -TlsArgs $Strategies[0].Tls -Config $cfg | Out-Null
        $script:ExitCode = 1
    }
}

function Invoke-ApplyStrategy([string]$StrategyName) {
    $st = Get-StrategyByName $StrategyName
    if (-not $st) {
        Out-Line "[HATA] Geçersiz strateji: '$StrategyName'" "Red" "ERROR"
        $script:ExitCode = 1
        return
    }

    Out-Line "`n=== Strateji Uygulanıyor: $($st.Name) ===" "Cyan" "INFO"
    Out-Line "[i] Teknik profil: $($st.Desc)" "Gray"

    $binDir = Get-SafeBinDir -SyncFiles
    $cfg = Get-AppConfig $ScriptBin
    $missing = @(Test-RequiredFiles $binDir)
    if ($missing.Count -gt 0) {
        Out-Line "[HATA] Eksik dosyalar: $($missing -join ', ')" "Red" "ERROR"
        $script:ExitCode = 1
        return
    }

    Stop-AllDpiServices
    Set-UniversalDns -ProviderName $cfg.DnsProvider -Silent | Out-Null

    $started = Install-Zapret2Strategy -BinDir $binDir -TlsArgs $st.Tls -Config $cfg
    if (-not $started) {
        Out-Line "[HATA] $($st.Name) servisi başlatılamadı." "Red" "ERROR"
        $script:ExitCode = 1
        return
    }

    $cfg.ActiveStrategy = $st.Name
    Save-AppConfig $ScriptBin $cfg
    if ($binDir -ne $ScriptBin) { Save-AppConfig $binDir $cfg }

    $res = Test-CoreTargetsFast
    if ($res.Passed) {
        Out-Line "[OK] $($st.Name) aktif ve doğrulandı (Discord: $($res.Discord.Ms) ms, Roblox: $($res.Roblox.Ms) ms, Steam: $($res.Steam.Ms) ms)." "Green" "INFO"
    } else {
        Out-Line "[UYARI] $($st.Name) yüklendi ancak testte sorun görüldü ($($res.FailReason))." "Yellow" "WARN"
    }
}

function Invoke-Benchmark {
    Out-Line "`n=== Strateji Kıyaslama (Benchmark) ===" "Cyan" "INFO"
    $binDir = Get-SafeBinDir -SyncFiles
    $cfg = Get-AppConfig $ScriptBin
    $prevStrategy = $cfg.ActiveStrategy

    $missing = @(Test-RequiredFiles $binDir)
    if ($missing.Count -gt 0) {
        Out-Line "[HATA] Eksik dosyalar: $($missing -join ', ')" "Red" "ERROR"
        $script:ExitCode = 1
        return
    }

    Set-UniversalDns -ProviderName $cfg.DnsProvider -Silent | Out-Null
    $results = @()

    foreach ($st in $Strategies) {
        Out-Line "  -> Test ediliyor: $($st.Name) ($($st.Desc))..." "DarkCyan"
        Stop-AllDpiServices
        $started = Install-Zapret2Strategy -BinDir $binDir -TlsArgs $st.Tls -Config $cfg
        if (-not $started) {
            Out-Line "     [FAIL] Servis başlatılamadı." "Red"
            $results += @{ Strategy = $st; Passed = $false; AvgMs = 99999; Summary = "Başlatılamadı" }
            continue
        }

        $res = Test-CoreTargetsFast
        if ($res.Passed) {
            Out-Line "     [OK] Ortalama $($res.AvgMs) ms (DC:$($res.Discord.Ms)ms RB:$($res.Roblox.Ms)ms SM:$($res.Steam.Ms)ms)" "Green"
            $results += @{ Strategy = $st; Passed = $true; AvgMs = $res.AvgMs; Summary = "$($res.AvgMs) ms" }
        } else {
            Out-Line "     [FAIL] $($res.FailReason)" "Yellow"
            $results += @{ Strategy = $st; Passed = $false; AvgMs = 99999; Summary = $res.FailReason }
        }
    }

    $passed = @($results | Where-Object { $_.Passed } | Sort-Object { $_.AvgMs })
    Out-Line "`n--- Kıyaslama Özeti ---" "Cyan"
    foreach ($r in $results) {
        $tag = if ($r.Passed) { "[OK]  " } else { "[FAIL]" }
        $col = if ($r.Passed) { "Green" } else { "DarkYellow" }
        Out-Line "  $tag $($r.Strategy.Name.PadRight(9)) | $($r.Strategy.Desc.PadRight(36)) | $($r.Summary)" $col
    }

    if ($passed.Count -gt 0) {
        $best = $passed[0].Strategy
        Out-Line "`n[OK] En hızlı çalışan strateji seçildi: $($best.Name) ($($passed[0].AvgMs) ms)" "Green" "INFO"
        Stop-AllDpiServices
        Install-Zapret2Strategy -BinDir $binDir -TlsArgs $best.Tls -Config $cfg | Out-Null
        $cfg.ActiveStrategy = $best.Name
        Save-AppConfig $ScriptBin $cfg
        if ($binDir -ne $ScriptBin) { Save-AppConfig $binDir $cfg }
    } else {
        Out-Line "`n[UYARI] Hiçbir strateji tam testten geçemedi." "Red" "WARN"
        $restore = Get-StrategyByName $prevStrategy
        if (-not $restore) { $restore = $Strategies[0] }
        Stop-AllDpiServices
        Install-Zapret2Strategy -BinDir $binDir -TlsArgs $restore.Tls -Config $cfg | Out-Null
        Out-Line "[i] Önceki strateji geri yüklendi: $($restore.Name)" "Yellow"
        $script:ExitCode = 1
    }
}

function Invoke-Pause {
    Out-Line "`n=== Geçici Duraklatma ===" "Yellow" "INFO"
    sc.exe stop zapret2 2>$null | Out-Null
    for ($i = 0; $i -lt 12; $i++) {
        $svc = Get-Service -Name "zapret2" -ErrorAction SilentlyContinue
        if (-not $svc -or $svc.Status -eq "Stopped") { break }
        Start-Sleep -Milliseconds 250
    }
    sc.exe stop WinDivert 2>$null | Out-Null
    Reset-DnsToDhcp
    Out-Line "[OK] Duraklatıldı. Wi-Fi giriş ekranını geçtikten sonra Devam Et ile geri açabilirsiniz." "Green" "INFO"
}

function Invoke-Resume {
    Out-Line "`n=== Tekrar Başlatılıyor ===" "Cyan" "INFO"
    $cfg = Get-AppConfig $ScriptBin
    Set-UniversalDns -ProviderName $cfg.DnsProvider | Out-Null

    $svc = Get-Service -Name "zapret2" -ErrorAction SilentlyContinue
    if (-not $svc) {
        Out-Line "[UYARI] Servis kurulu değil. Önce Kur ve Başlat seçeneğini çalıştırın." "Yellow" "WARN"
        $script:ExitCode = 1
        return
    }

    sc.exe start zapret2 2>$null | Out-Null
    for ($i = 0; $i -lt 15; $i++) {
        Start-Sleep -Milliseconds 250
        $svc = Get-Service -Name "zapret2" -ErrorAction SilentlyContinue
        if ($svc -and $svc.Status -eq "Running") {
            Out-Line "[OK] Koruma tekrar aktif." "Green" "INFO"
            return
        }
    }
    Out-Line "[HATA] Servis başlatılamadı. Yeniden Kur veya WinDivert Sıfırla deneyin." "Red" "ERROR"
    $script:ExitCode = 1
}

function Invoke-Restart {
    Out-Line "`n=== Servis Yeniden Başlatılıyor ===" "Cyan" "INFO"
    $svc = Get-Service -Name "zapret2" -ErrorAction SilentlyContinue
    if (-not $svc) {
        Out-Line "[UYARI] Servis kurulu değil. Kurulum başlatılıyor..." "Yellow"
        Invoke-UniversalInstall
        return
    }

    $cfg = Get-AppConfig $ScriptBin
    $binDir = Get-SafeBinDir -SyncFiles
    $st = Get-StrategyByName $cfg.ActiveStrategy
    if (-not $st) { $st = $Strategies[0] }

    Stop-AllDpiServices
    $started = Install-Zapret2Strategy -BinDir $binDir -TlsArgs $st.Tls -Config $cfg
    if ($started) {
        Out-Line "[OK] Servis ve hariç tutma listesi güncel ayarlarla yeniden başlatıldı ($($st.Name))." "Green" "INFO"
    } else {
        Out-Line "[HATA] Servis yeniden başlatılamadı." "Red" "ERROR"
        $script:ExitCode = 1
    }
}

function Invoke-ResetWinDivert {
    Out-Line "`n=== WinDivert Sürücüsü Sıfırlanıyor ===" "Cyan" "INFO"
    $cfg = Get-AppConfig $ScriptBin
    $binDir = Get-SafeBinDir -SyncFiles
    $st = Get-StrategyByName $cfg.ActiveStrategy
    if (-not $st) { $st = $Strategies[0] }

    Stop-AllDpiServices
    Start-Sleep -Milliseconds 600
    $started = Install-Zapret2Strategy -BinDir $binDir -TlsArgs $st.Tls -Config $cfg
    if ($started) {
        Out-Line "[OK] WinDivert sıfırlandı ve Zapret2 servisi yeniden başlatıldı ($($st.Name))." "Green" "INFO"
    } else {
        Out-Line "[HATA] WinDivert sıfırlandı ancak servis başlatılamadı. Antivirüs veya yeniden başlatma gerekebilir." "Red" "ERROR"
        $script:ExitCode = 1
    }
}

function Invoke-Uninstall {
    Out-Line "`n=== Kaldırma Başlatılıyor ===" "Yellow" "INFO"
    Disable-NetSyncTask
    Stop-AllDpiServices
    Reset-DnsToDhcp

    $cfg = Get-AppConfig $ScriptBin
    $cfg.ActiveStrategy = ""
    Save-AppConfig $ScriptBin $cfg

    $programRoot = "C:\ProgramData\Zapret2-Portable"
    if ($ScriptBin -ne $ProgramSafe -and (Test-Path $programRoot)) {
        Remove-Item -Path $programRoot -Recurse -Force -ErrorAction SilentlyContinue
    }

    Out-Line "[OK] Program servisi kaldırıldı ve ağ ayarları sıfırlandı." "Green" "INFO"
}

function Invoke-SetDns([string]$Provider) {
    if (-not $DnsProviders.Contains($Provider)) {
        Out-Line "[HATA] Geçersiz DNS sağlayıcı: $Provider" "Red" "ERROR"
        $script:ExitCode = 1
        return
    }
    $cfg = Get-AppConfig $ScriptBin
    $cfg.DnsProvider = $Provider
    Save-AppConfig $ScriptBin $cfg
    $safeBin = Get-SafeBinDir
    if ($safeBin -ne $ScriptBin) { Save-AppConfig $safeBin $cfg }
    $ok = Set-UniversalDns -ProviderName $Provider
    if (-not $ok) { $script:ExitCode = 1 }
}

function Invoke-FlushDns {
    Clear-DnsClientCache -ErrorAction SilentlyContinue
    Out-Line "[OK] Windows DNS önbelleği temizlendi." "Green" "INFO"
}

function Invoke-SetOption([string]$Name, [string]$Value) {
    $cfg = Get-AppConfig $ScriptBin
    $boolVal = ($Value -match "^(1|true|on|evet)$")
    $needRestart = $false

    switch ($Name) {
        "Ipv6Filter" {
            $cfg.Ipv6Filter = $boolVal
            $needRestart = $true
            Out-Line "[OK] IPv6 DPI filtresi: $(if ($boolVal) { 'Açık' } else { 'Kapalı' })" "Green" "INFO"
        }
        "QuicBypass" {
            $cfg.QuicBypass = $boolVal
            $needRestart = $true
            Out-Line "[OK] QUIC (UDP 443) bypass: $(if ($boolVal) { 'Açık' } else { 'Kapalı' })" "Green" "INFO"
        }
        default {
            Out-Line "[HATA] Bilinmeyen ayar: $Name" "Red" "ERROR"
            $script:ExitCode = 1
            return
        }
    }

    Save-AppConfig $ScriptBin $cfg
    $safeBin = Get-SafeBinDir
    if ($safeBin -ne $ScriptBin) { Save-AppConfig $safeBin $cfg }

    if ($needRestart) {
        $svc = Get-Service -Name "zapret2" -ErrorAction SilentlyContinue
        if ($svc -and $svc.Status -eq "Running") {
            Invoke-Restart
        }
    }
}

function Invoke-ToggleNetSync {
    if (Test-NetSyncTask) {
        Disable-NetSyncTask
        Out-Line "`n[OK] Ağ değişimi otomatik DNS takibi kapatıldı." "Yellow" "INFO"
    } else {
        $binDir = Get-SafeBinDir
        if (Enable-NetSyncTask $binDir) {
            Out-Line "`n[OK] Ağ değişimi otomatik DNS takibi açıldı." "Green" "INFO"
            Out-Line "[i] Yeni bir Wi-Fi ağına bağlandığınızda şifreli DNS otomatik uygulanacak." "Gray"
        } else {
            Out-Line "`n[HATA] Zamanlanmış görev oluşturulamadı." "Red" "ERROR"
            $script:ExitCode = 1
        }
    }
}

function Invoke-SyncDns {
    $svc = Get-Service -Name "zapret2" -ErrorAction SilentlyContinue
    if ($svc -and $svc.Status -eq "Running") {
        $cfg = Get-AppConfig $ScriptBin
        Set-UniversalDns -ProviderName $cfg.DnsProvider -Silent | Out-Null
        Write-AppLog "NetSync: $($cfg.DnsProvider) DNS otomatik yenilendi." "INFO"
    }
}

function Get-ActivePhysicalDnsLabel([string]$FallbackProvider) {
    $addrs = @([System.Net.NetworkInformation.NetworkInterface]::GetAllNetworkInterfaces() |
        Where-Object {
            $_.OperationalStatus -eq 'Up' -and
            $_.NetworkInterfaceType -in @('Ethernet', 'Wireless80211') -and
            $_.Description -notmatch 'Virtual|Hyper-V|VMware|Tailscale|TAP|TUN|Loopback|Bluetooth|Wi-Fi Direct'
        } |
        ForEach-Object { $_.GetIPProperties().DnsAddresses } |
        ForEach-Object { $_.IPAddressToString })

    if ($addrs -contains "1.1.1.1" -or $addrs -contains "2606:4700:4700::1111") { return "Cloudflare • Şifreli" }
    if ($addrs -contains "8.8.8.8" -or $addrs -contains "2001:4860:4860::8888") { return "Google • Şifreli" }
    if ($addrs -contains "9.9.9.9" -or $addrs -contains "2620:fe::fe")         { return "Quad9 • Şifreli" }
    if ($addrs -contains "94.140.14.14" -or $addrs -contains "2a10:50c0::ad1:ff") { return "AdGuard • Şifreli" }
    if ($addrs.Count -eq 0) { return "$FallbackProvider • Beklemede" }
    return "Otomatik ($($addrs[0]))"
}

function Get-ConflictSummary {
    $issues = @()

    foreach ($pName in @("goodbyedpi", "warp-svc", "Cloudflare WARP", "winws2")) {
        $p = Get-Process -Name $pName -ErrorAction SilentlyContinue
        if ($p) { $issues += "Çalışan süreç: $pName" }
    }

    $winwsProcs = @(Get-Process -Name "winws" -ErrorAction SilentlyContinue)
    if ($winwsProcs.Count -gt 1) {
        $issues += "Birden fazla winws.exe çalışıyor ($($winwsProcs.Count) adet)"
    }

    $inet = Get-ItemProperty "HKCU:\Software\Microsoft\Windows\CurrentVersion\Internet Settings" -ErrorAction SilentlyContinue
    if ($inet -and $inet.ProxyEnable -eq 1 -and $inet.ProxyServer) {
        $issues += "Sistem Proxy aktif: $($inet.ProxyServer)"
    }

    $vpnNics = @(Get-NetAdapter -ErrorAction SilentlyContinue | Where-Object {
        $_.Status -eq "Up" -and $_.InterfaceDescription -match "WireGuard|OpenVPN|Wintun|TAP-Windows|NordLynx|ProtonVPN|Mullvad|Cloudflare"
    })
    foreach ($v in $vpnNics) {
        $issues += "Aktif VPN adaptörü: $($v.Name) ($($v.InterfaceDescription))"
    }

    if ($issues.Count -eq 0) { return "Çakışma yok" }
    return ($issues -join "; ")
}

function Get-SystemSnapshot {
    $build = [Environment]::OSVersion.Version.Build
    $winVer = if ($build -ge 22000) { "Windows 11 (Build $build)" } else { "Windows 10 (Build $build)" }

    $ispRaw = & curl.exe -s --max-time 4 https://ipinfo.io/org 2>$null
    $ispText = if ($ispRaw -and $ispRaw.Trim() -match '^AS\d+\s+.+$' -and $ispRaw.Length -lt 120) { $ispRaw.Trim() } else { "Alınamadı" }

    $z2 = Get-Service -Name "zapret2" -ErrorAction SilentlyContinue
    $svcText = if ($z2 -and $z2.Status -eq "Running") { "Çalışıyor" } elseif ($z2) { "Durdurulmuş" } else { "Kurulu değil" }

    $wdRaw = sc.exe query WinDivert 2>$null | Out-String
    $wdText = if ($wdRaw -match "RUNNING") { "Çalışıyor" } elseif ($wdRaw -match "STOPPED") { "Durduruldu" } else { "Yüklü değil" }

    $winwsProc = Get-Process -Name "winws" -ErrorAction SilentlyContinue | Select-Object -First 1
    $procText = if ($winwsProc) {
        $ramMb = [math]::Round($winwsProc.WorkingSet64 / 1MB, 1)
        $uptime = ""
        try {
            $ts = (Get-Date) - $winwsProc.StartTime
            $uptime = if ($ts.TotalHours -ge 1) { "$([int]$ts.TotalHours)sa $($ts.Minutes)dk" } else { "$($ts.Minutes)dk $($ts.Seconds)sn" }
        } catch {}
        "PID $($winwsProc.Id) | ${ramMb} MB" + $(if ($uptime) { " | $uptime" } else { "" })
    } else {
        "Çalışmıyor"
    }

    $cfg = Get-AppConfig $ScriptBin
    $dnsLabel = Get-ActivePhysicalDnsLabel $cfg.DnsProvider

    $activeBin = $ScriptBin
    $imagePath = ""
    $svcReg = Get-ItemProperty "HKLM:\SYSTEM\CurrentControlSet\Services\zapret2" -ErrorAction SilentlyContinue
    if ($svcReg -and $svcReg.ImagePath) {
        $imagePath = [string]$svcReg.ImagePath
        if ($imagePath -match '"([^"]+\\winws\.exe)"') {
            $activeBin = Split-Path -Parent $Matches[1]
        }
    }

    $missing = @(Test-RequiredFiles $activeBin)
    $filesText = if ($missing.Count -eq 0) { "Tam ($activeBin)" } else { "Eksik: $($missing -join ', ')" }

    $defText = "Bilinmiyor"
    try {
        $mp = Get-MpPreference -ErrorAction Stop
        $exPaths = @($mp.ExclusionPath)
        $matched = $exPaths | Where-Object { $_ -and ($activeBin.StartsWith($_, [System.StringComparison]::OrdinalIgnoreCase) -or $AppRoot.StartsWith($_, [System.StringComparison]::OrdinalIgnoreCase)) }
        $defText = if ($matched) { "Ekli" } else { "Ekli değil" }
    } catch {
        $defText = "Okunamadı (Farklı AV veya yetki)"
    }

    $dohText = "Desteklenmiyor (Win10)"
    if ($build -ge 22000) {
        try {
            $prov = $DnsProviders[$cfg.DnsProvider]
            $dohEntries = @(Get-DnsClientDohServerAddress -ServerAddress $prov.V4[0] -ErrorAction Stop)
            if ($dohEntries.Count -gt 0) {
                $dohText = "Aktif ($($dohEntries[0].DohTemplate))"
            } else {
                $dohText = "Kayıtlı değil"
            }
        } catch {
            $dohText = "Kayıtlı değil"
        }
    }

    $conflicts = Get-ConflictSummary

    return [ordered]@{
        Sistem    = $winVer
        Internet  = $ispText
        Servis    = $svcText
        Strateji  = $(if ($cfg.ActiveStrategy) { $cfg.ActiveStrategy } else { "Yok" })
        Surucu    = $wdText
        Surec     = $procText
        DNS       = $dnsLabel
        DoH       = $dohText
        IPv6      = $(if ($cfg.Ipv6Filter) { "Açık" } else { "Kapalı" })
        QUIC      = $(if ($cfg.QuicBypass) { "Açık" } else { "Kapalı" })
        Dosyalar  = $filesText
        Defender  = $defText
        Cakisma   = $conflicts
        Komut     = $(if ($imagePath) { $imagePath } else { "Servis kurulu değil" })
        Missing   = $missing
    }
}

function Invoke-Diagnose {
    Out-Line "`n=== Kapsamlı Bağlantı ve Sistem Testi ===" "Cyan" "INFO"
    $snap = Get-SystemSnapshot

    foreach ($k in @("Sistem","Internet","Servis","Strateji","Surucu","Surec","DNS","DoH","IPv6","QUIC","Dosyalar","Defender","Cakisma","Komut")) {
        Write-Host "[SYS] $k=$($snap[$k])"
    }

    Out-Line ("Sistem        : {0}" -f $snap.Sistem) "Gray"
    Out-Line ("İnternet/ISS  : {0}" -f $snap.Internet) "Gray"
    Out-Line ("Servis Durumu : {0} ({1})" -f $snap.Servis, $snap.Strateji) "Gray"
    Out-Line ("Sürücü        : {0}" -f $snap.Surucu) "Gray"
    Out-Line ("Süreç         : {0}" -f $snap.Surec) "Gray"
    Out-Line ("DNS / DoH     : {0} | {1}" -f $snap.DNS, $snap.DoH) "Gray"
    Out-Line ("Dosyalar      : {0}" -f $snap.Dosyalar) "Gray"
    Out-Line ("Defender      : {0}" -f $snap.Defender) "Gray"
    Out-Line ("Çakışma       : {0}" -f $snap.Cakisma) $(if ($snap.Cakisma -eq "Çakışma yok") { "Gray" } else { "Yellow" })

    $targets = @(
        @{ Name = "Discord"; Url = "https://discord.com"; Required = $true },
        @{ Name = "Roblox";  Url = "https://www.roblox.com"; Required = $true },
        @{ Name = "Steam";   Url = "https://store.steampowered.com"; Required = $true },
        @{ Name = "YouTube"; Url = "https://www.youtube.com"; Required = $false },
        @{ Name = "X";       Url = "https://x.com"; Required = $false },
        @{ Name = "Google";  Url = "https://www.google.com"; Required = $true }
    )

    Out-Line "`nSite Testleri:" "Cyan"
    $probeMap = @{}
    foreach ($t in $targets) {
        $p = Test-HttpProbe $t.Url 5
        $probeMap[$t.Name] = $p
        Emit-ProbeRecord $t.Name $p
        $col = if ($p.Ok) { "Green" } else { "Red" }
        Out-Line ("  {0,-8}: {1}" -f $t.Name, (Format-ProbeText $p)) $col
    }

    $dcOk = $probeMap["Discord"].Ok
    $rbOk = $probeMap["Roblox"].Ok
    $smOk = $probeMap["Steam"].Ok
    $ggOk = $probeMap["Google"].Ok

    if ($dcOk -and $rbOk -and $smOk -and $ggOk) {
        Out-Line "`n[SONUÇ] Tüm çekirdek hedefler sorunsuz çalışıyor." "Green" "INFO"
    } elseif (-not $ggOk) {
        Out-Line "`n[SONUÇ] Genel internet bağlantısı yok. Duraklat seçeneğiyle ağınızı kontrol edin." "Red" "WARN"
    } elseif ($snap.Missing.Count -gt 0) {
        Out-Line "`n[SONUÇ] Dosyalar eksik ($($snap.Missing -join ', ')). Antivirüs istisnası ekleyip yeniden kurun." "Red" "ERROR"
    } else {
        Out-Line "`n[SONUÇ] Genel internet var ama bazı engelli siteler açılmıyor. Farklı strateji veya Kıyaslama (Benchmark) deneyin." "Yellow" "WARN"
    }
}

function Invoke-ProbeUrl([string]$Target) {
    if (-not $Target) {
        Out-Line "[HATA] Test edilecek URL/domain girilmedi." "Red"
        $script:ExitCode = 1
        return
    }
    $clean = $Target.Trim()
    if ($clean -notmatch "^https?://") {
        $clean = "https://$clean"
    }
    $label = $clean -replace "^https?://", "" -replace "/.*$", ""
    Out-Line "`n=== Özel Site Testi: $clean ===" "Cyan"
    $p = Test-HttpProbe $clean 6
    Emit-ProbeRecord $label $p
    $col = if ($p.Ok) { "Green" } else { "Red" }
    Out-Line ("  {0}: {1}" -f $label, (Format-ProbeText $p)) $col
    if ($p.Ip) { Out-Line "  IP Adresi: $($p.Ip)" "Gray" }
}

function Invoke-ExportReport {
    if (-not (Test-Path $LogsDir)) {
        New-Item -ItemType Directory -Path $LogsDir -Force | Out-Null
    }
    $stamp = Get-Date -Format "yyyyMMdd-HHmmss"
    $reportPath = Join-Path $LogsDir "debug-rapor-$stamp.txt"

    $snap = Get-SystemSnapshot
    $sb = New-Object System.Text.StringBuilder
    [void]$sb.AppendLine("=== YasakSikici 3000 Debug Raporu ===")
    [void]$sb.AppendLine("Tarih: $(Get-Date -Format 'yyyy-MM-dd HH:mm:ss')")
    [void]$sb.AppendLine("")
    foreach ($k in @("Sistem","Internet","Servis","Strateji","Surucu","Surec","DNS","DoH","IPv6","QUIC","Dosyalar","Defender","Cakisma","Komut")) {
        [void]$sb.AppendLine(("{0,-12}: {1}" -f $k, $snap[$k]))
    }
    [void]$sb.AppendLine("")
    [void]$sb.AppendLine("--- Site Testleri ---")
    foreach ($t in @(
        @{ Name = "Discord"; Url = "https://discord.com" },
        @{ Name = "Roblox";  Url = "https://www.roblox.com" },
        @{ Name = "Steam";   Url = "https://store.steampowered.com" },
        @{ Name = "YouTube"; Url = "https://www.youtube.com" },
        @{ Name = "Google";  Url = "https://www.google.com" }
    )) {
        $p = Test-HttpProbe $t.Url 5
        [void]$sb.AppendLine(("{0,-10}: {1} | IP={2}" -f $t.Name, (Format-ProbeText $p), $p.Ip))
    }

    $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
    [System.IO.File]::WriteAllText($reportPath, $sb.ToString(), $utf8NoBom)
    Out-Line "[OK] Debug raporu kaydedildi: $reportPath" "Green" "INFO"
}

function Add-DefenderExclusion {
    $binDir = Get-SafeBinDir
    try {
        Add-MpPreference -ExclusionPath $AppRoot -ErrorAction Stop
        if ($binDir -ne $ScriptBin) {
            Add-MpPreference -ExclusionPath $binDir -ErrorAction SilentlyContinue
        }
        Out-Line "[OK] Windows Güvenlik istisnası eklendi ($AppRoot)." "Green" "INFO"
    } catch {
        Out-Line "[UYARI] İstisna eklenemedi: $($_.Exception.Message)" "Yellow" "WARN"
        $script:ExitCode = 1
    }
}

function Show-StatusHeader {
    $z2 = Get-Service -Name "zapret2" -ErrorAction SilentlyContinue
    $cfg = Get-AppConfig $ScriptBin
    $netSync = if (Test-NetSyncTask) { "Açık" } else { "Kapalı" }
    $activeDns = Get-ActivePhysicalDnsLabel $cfg.DnsProvider

    Clear-Host
    Write-Host "==============================================" -ForegroundColor Cyan
    Write-Host "            YASAKSİKİCİ 3000 v2.0            " -ForegroundColor Cyan
    Write-Host "==============================================" -ForegroundColor Cyan

    Write-Host "  Koruma   : " -NoNewline
    if ($z2 -and $z2.Status -eq "Running") {
        Write-Host "[ AKTİF ]" -ForegroundColor Green -NoNewline
        if ($cfg.ActiveStrategy) {
            Write-Host " - $($cfg.ActiveStrategy)" -ForegroundColor DarkGray
        } else {
            Write-Host ""
        }
    } elseif ($z2) {
        Write-Host "[ DURDURULDU ]" -ForegroundColor Yellow
    } else {
        Write-Host "[ KURULU DEĞİL ]" -ForegroundColor Red
    }

    Write-Host "  DNS      : $activeDns" -ForegroundColor Gray
    Write-Host "  Ağ Takip : $netSync" -ForegroundColor Gray
    Write-Host "----------------------------------------------" -ForegroundColor DarkGray
}

function Invoke-SelectDnsMenu {
    $cfg = Get-AppConfig $ScriptBin
    Write-Host "`n=== Şifreli DNS Seçimi ===" -ForegroundColor Cyan
    Write-Host "Şu an seçili: $($cfg.DnsProvider)" -ForegroundColor Gray
    Write-Host " [1] Cloudflare - 1.1.1.1"
    Write-Host " [2] Google     - 8.8.8.8"
    Write-Host " [3] Quad9      - 9.9.9.9"
    Write-Host " [4] AdGuard    - 94.140.14.14 (Reklamsız)"
    Write-Host " [0] İptal"
    $c = Read-Host "Seçiminiz"

    $chosen = switch ($c) {
        "1" { "Cloudflare" }
        "2" { "Google" }
        "3" { "Quad9" }
        "4" { "AdGuard" }
        default { $null }
    }
    if (-not $chosen) { return }
    Invoke-SetDns $chosen
}

switch ($Action) {
    "Install"        { Invoke-UniversalInstall }
    "Uninstall"      { Invoke-Uninstall }
    "Pause"          { Invoke-Pause }
    "Resume"         { Invoke-Resume }
    "Restart"        { Invoke-Restart }
    "Diagnose"       { Invoke-Diagnose }
    "ProbeUrl"       { Invoke-ProbeUrl $Url }
    "Benchmark"      { Invoke-Benchmark }
    "ApplyStrategy"  { Invoke-ApplyStrategy $Strategy }
    "SyncDns"        { Invoke-SyncDns }
    "FlushDns"       { Invoke-FlushDns }
    "ToggleNetSync"  { Invoke-ToggleNetSync }
    "AddExclusion"   { Add-DefenderExclusion }
    "ResetWinDivert" { Invoke-ResetWinDivert }
    "ExportReport"   { Invoke-ExportReport }
    "SetDns"         { Invoke-SetDns $DnsProvider }
    "SetOption"      { Invoke-SetOption $OptionName $OptionValue }
    "Menu" {
        while ($true) {
            Show-StatusHeader
            Write-Host " [1] Kur ve Başlat (Otomatik En İyi Strateji)"
            Write-Host " [2] Duraklat - Otel veya Kafe Wi-Fi İçin"
            Write-Host " [3] Devam Et - Tekrar Aç"
            Write-Host " [4] Yeniden Başlat"
            Write-Host " [5] Şifreli DNS Seç (Cloudflare / Google / Quad9 / AdGuard)"
            Write-Host " [6] Ağ Değişimi Otomatik DNS Aç / Kapat"
            Write-Host " [7] Kapsamlı Bağlantı & Sistem Testi"
            Write-Host " [8] Strateji Kıyaslama (Benchmark)"
            Write-Host " [9] Windows Güvenlik İstisnası Ekle"
            Write-Host " [10] WinDivert Sürücüsünü Sıfırla"
            Write-Host " [11] Tamamen Kaldır ve Sıfırla"
            Write-Host " [0] Çıkış"
            Write-Host "==============================================" -ForegroundColor Cyan
            $choice = Read-Host "Seçiminiz"

            switch ($choice) {
                "1"  { Invoke-UniversalInstall; Read-Host "`nDevam etmek için Enter'a basın" }
                "2"  { Invoke-Pause; Read-Host "`nDevam etmek için Enter'a basın" }
                "3"  { Invoke-Resume; Read-Host "`nDevam etmek için Enter'a basın" }
                "4"  { Invoke-Restart; Read-Host "`nDevam etmek için Enter'a basın" }
                "5"  { Invoke-SelectDnsMenu; Read-Host "`nDevam etmek için Enter'a basın" }
                "6"  { Invoke-ToggleNetSync; Read-Host "`nDevam etmek için Enter'a basın" }
                "7"  { Invoke-Diagnose; Read-Host "`nDevam etmek için Enter'a basın" }
                "8"  { Invoke-Benchmark; Read-Host "`nDevam etmek için Enter'a basın" }
                "9"  { Add-DefenderExclusion; Read-Host "`nDevam etmek için Enter'a basın" }
                "10" { Invoke-ResetWinDivert; Read-Host "`nDevam etmek için Enter'a basın" }
                "11" { Invoke-Uninstall; Read-Host "`nDevam etmek için Enter'a basın" }
                "0"  { exit 0 }
                default { Write-Host "Geçersiz seçim." -ForegroundColor Red; Start-Sleep -Seconds 1 }
            }
        }
    }
}

if (-not $NoPause -and $Action -ne "Menu" -and $Action -ne "SyncDns") {
    Write-Host ""
    Read-Host "Çıkmak için Enter'a basın"
}

exit $ExitCode
