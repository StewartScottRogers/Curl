param([string]$Group)
$g=@{
 a='Hosts/Curl/Curl.Console.UnitTests,Hosts/Api/Curl.Api.UnitTests'
 b='Transfer/Engine/Curl.Engine.UnitTests,Transfer/Networking/Curl.Networking.UnitTests,Conformance/Extended/Curl.Conformance.Extended.UnitTests,Conformance/Harness/Curl.Conformance.UnitTests'
 c='Extended/Abstractions/Curl.Extension.Abstractions.UnitTests,Extended/Features/Dane/Curl.Extension.Dane.UnitTests,Extended/Features/WireGuard/Curl.Extension.WireGuard.UnitTests,Extended/Features/SshJump/Curl.Extension.SshJump.UnitTests,Extended/Features/EncryptedDns/Curl.Extension.EncryptedDns.UnitTests,Extended/Features/NamedPipe/Curl.Extension.NamedPipe.UnitTests,Extended/Features/ObliviousDoh/Curl.Extension.ObliviousDoh.UnitTests,Extended/Features/QuicMigration/Curl.Extension.QuicMigration.UnitTests,Extended/Features/VirtualMachineSocket/Curl.Extension.VirtualMachineSocket.UnitTests,Extended/Composition/Curl.Extension.Composition.UnitTests,Original/Protocols/Ftp/Curl.Original.Protocol.Ftp.UnitTests,Protocols/Abstractions/Curl.Protocol.Abstractions.UnitTests'
}
& $PSScriptRoot/test.ps1 -Name "r3$Group" -Projects $g[$Group]
