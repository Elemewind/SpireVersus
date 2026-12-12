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
function Endpoint([ulong]$id, $role, [switch]$Arena) {
    $record = @{ Id = $id; Role = $role; Handlers = @{}; Packets = [Collections.ArrayList]::new() }
    if (!$Arena) { $proxy = [Reflection.DispatchProxy]::Create[MegaCrit.Sts2.Core.Multiplayer.Game.INetGameService, TestLobby]() }
    elseif ($role -eq 'Host') { $proxy = [Reflection.DispatchProxy]::Create[MegaCrit.Sts2.Core.Multiplayer.Game.INetHostGameService, TestLobby]() }
    else { $proxy = [Reflection.DispatchProxy]::Create[MegaCrit.Sts2.Core.Multiplayer.Game.INetClientGameService, TestLobby]() }
    $record.Subscriptions = 0
    $proxy.Handler = {
        param($method, $parameters)
        switch ($method.Name) {
            get_Type { return $record.Role }
            get_NetId { return $record.Id }
            get_IsConnected { return !$record.Disconnected }
            { $_.StartsWith('add_') } { $record.Subscriptions++ }
            { $_.StartsWith('remove_') } { $record.Subscriptions-- }
            RegisterMessageHandler { $record.Handlers[$method.GetGenericArguments()[0].Name] = $parameters[0] }
            UnregisterMessageHandler {
                if (!$parameters[0].Equals($record.Handlers[$method.GetGenericArguments()[0].Name])) { throw 'Wrong handler removed' }
                $record.Handlers.Remove($method.GetGenericArguments()[0].Name)
            }
            SendMessage {
                $writer = [MegaCrit.Sts2.Core.Multiplayer.Serialization.PacketWriter]::new()
                $parameters[0].Serialize($writer)
                $reader = [MegaCrit.Sts2.Core.Multiplayer.Serialization.PacketReader]::new()
                $reader.Reset($writer.Buffer)
                $copy = [Activator]::CreateInstance($parameters[0].GetType())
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


