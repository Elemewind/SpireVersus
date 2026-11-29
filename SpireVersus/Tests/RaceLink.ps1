param([Parameter(Mandatory)][string]$GameDir)
$ErrorActionPreference = 'Stop'
& "$PSScriptRoot/../Build.ps1" $GameDir
$data = Join-Path $GameDir data_sts2_windows_x86_64
[void][Reflection.Assembly]::LoadFrom("$data/GodotSharp.dll")
[void][Reflection.Assembly]::LoadFrom("$data/sts2.dll")
[void][Reflection.Assembly]::LoadFrom((Resolve-Path "$PSScriptRoot/../artifacts/SpireVersus.dll").Path)
Add-Type -TypeDefinition @"
using System;
using System.Reflection;
public class TestLobby : DispatchProxy {
    public Func<MethodInfo, object[], object> Handler;
    protected override object Invoke(MethodInfo method, object[] args) => Handler(method, args);
}
"@
function Endpoint([ulong]$id, $role) {
    $record = @{ Id = $id; Role = $role; Handler = $null; Packets = [Collections.ArrayList]::new() }
    $proxy = [Reflection.DispatchProxy]::Create[MegaCrit.Sts2.Core.Multiplayer.Game.INetGameService, TestLobby]()
    $proxy.Handler = {
        param($method, $parameters)
        switch ($method.Name) {
            get_Type { return $record.Role }
            get_NetId { return $record.Id }
            get_IsConnected { return $true }
            RegisterMessageHandler { $record.Handler = $parameters[0] }
            UnregisterMessageHandler {
                if (!$parameters[0].Equals($record.Handler)) { throw 'Wrong handler removed' }
                $record.Handler = $null
            }
            SendMessage {
                $writer = [MegaCrit.Sts2.Core.Multiplayer.Serialization.PacketWriter]::new()
                $parameters[0].Serialize($writer)
                $reader = [MegaCrit.Sts2.Core.Multiplayer.Serialization.PacketReader]::new()
                $reader.Reset($writer.Buffer)
                $copy = [SpireVersus.Network.ProgressMessage]::new()
                $copy.Deserialize($reader)
                [void]$record.Packets.Add(@{ Target=$parameters[1]; Message=$copy; Sender=$record.Id })
            }
            default { throw "Unexpected native API call $($method.Name)" }
        }
        return $null
    }.GetNewClosure()
    $record.Proxy = $proxy
    return $record
}

$a = Endpoint 11 ([MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType]::Host)
$b = Endpoint 22 ([MegaCrit.Sts2.Core.Multiplayer.Game.NetGameType]::Client)
$hostLink = [SpireVersus.Network.RaceLink]::new($a.Proxy,22,12345)
$clientLink = [SpireVersus.Network.RaceLink]::new($b.Proxy,11,12345)
$received = [Collections.Generic.List[string]]::new()
$listener = { param($act,$floor,$status) $received.Add("$act/$floor/$status") }.GetNewClosure()
$clientLink.add_OpponentAdvanced($listener)
try {
    $hostLink.Publish(0,8,'AtCheckpoint')
    $clientLink.Publish(0,3,'Exploring')
    $p = $a.Packets[0]
    if ($p.Target -ne 22 -or $p.Message.Session -ne 12345 -or $p.Message.Revision -ne 1) { throw 'Wire header' }
    $b.Handler.Invoke($p.Message,99)
    $stale = [SpireVersus.Network.ProgressMessage]::new()
    $stale.Session = 7
    $b.Handler.Invoke($stale,11)
    if ($received.Count -or $clientLink.RequiresResync) { throw 'Session isolation' }
    $b.Handler.Invoke($p.Message,11)
    $b.Handler.Invoke($p.Message,11)
    $a.Handler.Invoke($b.Packets[0].Message,22)
    if ($received.Count -ne 1 -or $received[0] -ne '0/8/AtCheckpoint') { throw 'Delivery or duplicate' }
    $hostLink.Publish(1,0,'Exploring')
    $hostLink.Publish(1,1,'Exploring')
    $b.Handler.Invoke($a.Packets[2].Message,11)
    if (!$clientLink.RequiresResync -or $received.Count -ne 1) { throw 'Gap handling' }
} finally { $hostLink.Dispose(); $clientLink.Dispose() }
if ($null -ne $a.Handler -or $null -ne $b.Handler) { throw 'Leaked handler' }
'Passed two simulated lobby endpoints with native packet round trip, divergent floors, sender/session checks, duplicate and gap handling, and cleanup.'
