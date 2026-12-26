# Curl code-quality audit

Measured 2026-12-23 18:12. Thresholds: line 100%, branch 100%, cyclomatic complexity 10, CRAP 30.

## Libraries

| Library | Line % | Branch % | Members | Failing | Worst CRAP |
| --- | ---: | ---: | ---: | ---: | ---: |
| Curl.Protocol.Abstractions.UnitLibrary | 99.77 | 99.22 | 608 | 2 | 15 |

## Curl.Protocol.Abstractions.UnitLibrary - 2 failing member(s)

| Member | Where | Line % | Branch % | Cx | CRAP | Fails | Uncovered lines |
| --- | --- | ---: | ---: | ---: | ---: | --- | --- |
| `StorageDownloadVerification.DeclaredBy(System.Func<string, string>, bool)` | Protocols\Abstractions\Curl.Protocol.Abstractions.UnitLibrary\StorageDownloadVerification.cs:19 | 63.16 | 70 | 10 | 15 | line branch | 29, 30, 31, 32, 33, 34, 35 |
| `HttpRequestOptions.AllowsRedirectTo(string)` | Protocols\Abstractions\Curl.Protocol.Abstractions.UnitLibrary\HttpRequestOptions.cs:172 | 100 | 40 | 10 | 10 | branch |  |

## Coverage exclusions in production code

- `CommandLine\Cli\Curl.Cli.UnitLibrary\PosixTerminalPasswordInput.cs:21` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin /dev/tty, tcgetattr and tcsetattr adapter, used off Windows only.")]
- `CommandLine\Cli\Curl.Cli.UnitLibrary\ProcessStandardError.cs:12` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin adapter over the process's real standard error.")]
- `CommandLine\Cli\Curl.Cli.UnitLibrary\UserDatabaseHomeDirectory.cs:19` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin getpwuid_r adapter, tested off Windows.")]
- `CommandLine\Cli\Curl.Cli.UnitLibrary\WindowsConsolePasswordInput.cs:18` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin CONIN$, SetConsoleMode and ReadConsole adapter that needs a real console.")]
- `Extended\Features\NamedPipe\Curl.Extension.NamedPipe.UnitLibrary\SystemNamedPipeOpener.cs:11` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin named pipe adapter; every line needs a live pipe.")]
- `Extended\Features\NamedPipe\Curl.Extension.NamedPipe.UnitLibrary\SystemNamedPipeOpener.cs:35` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin named pipe adapter; every line needs a live pipe.")]
- `Extended\Features\OsCredentialStore\Curl.Extension.OsCredentialStore.UnitLibrary\NativeWindowsCredentialReader.cs:11` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin CredReadW and CredFree adapter; the blob is decoded and tested in WindowsCredentialManagerStore.")]
- `Extended\Features\OsCredentialStore\Curl.Extension.OsCredentialStore.UnitLibrary\ProcessCommandRunner.cs:13` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin Process.Start adapter; what the tools print is parsed and tested in MacKeychainStore and LibsecretStore.")]
- `Extended\Features\VirtualMachineSocket\Curl.Extension.VirtualMachineSocket.UnitLibrary\SystemVirtualMachineSocketOpener.cs:49` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: needs a host that offers AF_VSOCK or AF_HYPERV.")]
- `Extended\Features\VirtualMachineSocket\Curl.Extension.VirtualMachineSocket.UnitLibrary\SystemVirtualMachineSocketOpener.cs:56` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: needs a live vsock or Hyper-V peer.")]
- `Extended\Features\WireGuard\Curl.Extension.WireGuard.UnitLibrary\Tunnel\SystemWireGuardUdpOpener.cs:9` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin UDP socket adapter; every line needs a live socket.")]
- `Extended\Protocols\McpClient\Curl.Extended.Protocol.McpClient.UnitLibrary\Stdio\McpServerProcessStarter.cs:16` - [ExcludeFromCodeCoverage(Justification = "ADR-1031: a thin System.Diagnostics.Process adapter.")]
- `Extended\Protocols\Plugin\Curl.Extended.Protocol.Plugin.UnitLibrary\HelperProgramDirectory.cs:12` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin file system adapter; its catch needs an unreadable directory.")]
- `Extended\Protocols\Plugin\Curl.Extended.Protocol.Plugin.UnitLibrary\SystemHelperProcessStarter.cs:12` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin Process adapter; every line needs a child process.")]
- `Extended\Protocols\Plugin\Curl.Extended.Protocol.Plugin.UnitLibrary\SystemHelperProcessStarter.cs:92` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin Process adapter; every line needs a child process.")]
- `Hosts\Curl\Curl.Console\NativeArgumentBlanking.cs:118` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-1265: picks the platform's argv writer, which only that platform has.")]
- `Hosts\Curl\Curl.Console\NativeArgumentBlanking.cs:133` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-1265: writes process memory through a file only Linux has.")]
- `Hosts\Curl\Curl.Console\NativeArgumentBlanking.cs:163` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-1265: a thin libSystem adapter only macOS has.")]
- `Hosts\Curl\Curl.Console\NativeExtendedAttributeWriter.cs:20` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-0320: a thin libc adapter, measured by the Integration run.")]
- `Hosts\Curl\Curl.Console\NativeInheritedFileDescriptor.cs:22` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-0869: a thin fcntl adapter, tested off Windows.")]
- `Hosts\Curl\Curl.Console\NativeRegularFileTest.cs:19` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-0332: a thin stat adapter, tested off Windows.")]
- `Hosts\Curl\Curl.Console\NativeSharedOffsetWrite.cs:17` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-0945: a thin WriteFile and write(2) adapter.")]
- `Hosts\Curl\Curl.Console\NativeTerminalWindowSize.cs:20` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-0866: a thin TIOCGWINSZ adapter, used off Windows.")]
- `Hosts\Curl\Curl.Console\PhysicalOutputPaths.cs:88` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: the platform picks the branch.")]
- `Hosts\Curl\Curl.Console\PhysicalOutputPaths.cs:105` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: the platform picks the branch.")]
- `Hosts\Curl\Curl.Console\RawByteFileName.cs:124` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-0920: a thin adapter over an open only Linux and macOS take raw bytes in.")]
- `Hosts\Curl\Curl.Console\RawByteFileName.cs:158` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-0920: a thin adapter over a mkdir only Linux and macOS take raw bytes in.")]
- `Hosts\Curl\Curl.Console\RawByteFileName.cs:199` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-0920: a thin adapter over a stat only Linux and macOS take raw bytes in.")]
- `Hosts\Curl\Curl.Console\RawByteFileName.cs:216` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-0920: a thin adapter over an unlink only Linux and macOS take raw bytes in.")]
- `Hosts\Curl\Curl.Console\RawCommandLineArguments.cs:23` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-0909: picks the platform's argv reader, which only that platform has.")]
- `Hosts\Curl\Curl.Console\RawCommandLineArguments.cs:84` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-0909: reads a file only Linux has.")]
- `Hosts\Curl\Curl.Console\RawCommandLineArguments.cs:103` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-0909: a thin libSystem adapter only macOS has.")]
- `Hosts\Curl\Curl.Console\StandardInputUploadStream.cs:65` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-1579: the process's standard input picks the branch.")]
- `Hosts\Curl\Curl.Console\StandardInputUploadStream.cs:155` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-1579: the platform picks the branch.")]
- `Hosts\Curl\Curl.Console\StandardInputUploadStream.cs:167` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-1373: the platform and the process's standard input pick the branch.")]
- `Hosts\Mcp\Curl.Mcp\Program.cs:8` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a two-line entry point that serves the real standard input and output, measured by Curl.Mcp.IntegrationTests (BL-2390).")]
- `Hosts\Mcp\Curl.Mcp\Tools\CurlCommandMcpToolJson.cs:10` - [ExcludeFromCodeCoverage(Justification = "ADR-0575: the JSON source generator writes every member; the tests reach them through CurlCommandMcpTool.")]
- `Hosts\Mcp\Curl.Mcp\Tools\TransferMcpToolJson.cs:11` - [ExcludeFromCodeCoverage(Justification = "ADR-0575: the JSON source generator writes every member; the tests reach them through TransferMcpTool.")]
- `Hosts\Mcp\Curl.Mcp\Tools\UrlMcpToolJson.cs:11` - [ExcludeFromCodeCoverage(Justification = "ADR-0575: the JSON source generator writes every member; the tests reach them through ParseUrlMcpTool and BuildUrlMcpTool.")]
- `Hosts\Mcp\Curl.Mcp\Tools\VersionMcpToolJson.cs:11` - [ExcludeFromCodeCoverage(Justification = "ADR-0575: the JSON source generator writes every member; the tests reach them through VersionMcpTool.")]
- `Hosts\Mcp\Curl.Mcp.Protocol.UnitLibrary\JsonRpc\JsonRpcJsonContext.cs:10` - [ExcludeFromCodeCoverage(Justification = "ADR-0575: the JSON source generator writes these members; the tests reach them through JsonRpcResponseWriter.")]
- `Hosts\Mcp\Curl.Mcp.Protocol.UnitLibrary\Model\McpModelJsonContext.cs:10` - [ExcludeFromCodeCoverage(Justification = "ADR-0575: the JSON source generator writes these members; the Model serialization tests reach them.")]
- `Original\Protocols\File\Curl.Original.Protocol.File.UnitLibrary\FileProtocolHandler.cs:395` - [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage(Justification = "ADR-0083: the platform picks the branch.")]
- `Original\Protocols\File\Curl.Original.Protocol.File.UnitLibrary\FileProtocolHandler.cs:403` - [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage(Justification = "ADR-0083: the platform picks the branch.")]
- `Original\Protocols\File\Curl.Original.Protocol.File.UnitLibrary\SourceLastWriteReaders.cs:88` - [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin adapter over statx and fgetattrlist, tested on Linux and macOS by FileProtocolHandlerSourceLastWriteTests.")]
- `Transfer\Core\Curl.Core.UnitLibrary\FileSystem\NativeFileTimeSetter.cs:19` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin adapter over SetFileTime and utimes, tested on each platform by PhysicalFileSystemTests.")]
- `Transfer\Core\Curl.Core.UnitLibrary\FileSystem\PhysicalFileSystem.cs:571` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-0839: a thin adapter over an open only Linux and macOS take raw bytes in.")]
- `Transfer\Core\Curl.Core.UnitLibrary\FileSystem\PhysicalFileSystem.ReplaceableMode.cs:50` - [ExcludeFromCodeCoverage(Justification = "ADR-0083, ADR-1368: a thin adapter over an fstat only Linux and macOS have.")]
- `Transfer\Engine\Curl.Engine.UnitLibrary\LinuxKerberosKeyring.cs:20` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin keyctl adapter, used on Linux only.")]
- `Transfer\Engine\Curl.Engine.UnitLibrary\UnixSocketKerberosKcmConnector.cs:12` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin Unix socket adapter; every line needs a live KCM daemon.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\DarwinFastOpenConnect.cs:18` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin adapter over macOS system calls, measured by the macOS test.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\DnsServerResolver.cs:53` - [ExcludeFromCodeCoverage(Justification = "Only passes the production pieces to the tested constructor.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\DnsServerResolver.cs:142` - [ExcludeFromCodeCoverage(Justification = "Reads this machine's interfaces; the lookup it feeds is tested through the injected one.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\DnsSocketOpener.cs:25` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\HandBuiltTlsConnection.cs:76` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\NonBlockingSocketSend.cs:28` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\QualityOfServiceSocketOptions.cs:49` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: the platform picks the branch.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\RevocationListDownload.cs:11` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin HTTP adapter that needs a live server; tests replace ServerCertificateVerification.FetchRevocationList.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\SslStreamConnection.cs:220` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\StreamConnection.cs:87` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\StreamConnection.cs:91` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\StreamConnection.cs:95` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\StreamConnection.cs:99` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\StreamConnection.cs:107` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\StreamConnection.cs:127` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\StreamConnection.cs:132` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\StreamConnection.cs:240` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\TcpDialer.cs:100` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\TcpDialer.cs:113` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\TcpDialer.cs:127` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\TcpDialer.cs:142` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\TcpDialer.cs:160` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\TcpDialer.cs:177` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: binds the real socket, as its method does.")] (string name) => TryBindToDevice(socket, name),
- `Transfer\Networking\Curl.Networking.UnitLibrary\TcpDialer.cs:179` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: binds the real socket, as its method does.")] (IPEndPoint localEndPoint) => BindLocalEnd(socket, localEndPoint, localPortCount, events),
- `Transfer\Networking\Curl.Networking.UnitLibrary\TcpDialer.cs:235` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\TcpDialer.cs:263` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\TcpDialer.cs:283` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\TcpDialer.cs:322` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\TcpDialer.cs:408` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: the platform picks the branch.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\TcpDialer.cs:428` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\TcpDialer.cs:463` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter whose branch the platform picks.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\TcpPendingConnection.cs:91` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\TerminalPemPassPhrasePrompt.cs:63` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: reads the process's own console, which the tests replace through ReadConsoleLine's parameters.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\TlsSessionVerificationKey.cs:139` - [ExcludeFromCodeCoverage]
- `Transfer\Networking\Curl.Networking.UnitLibrary\UdpDatagramChannel.cs:168` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Transfer\Networking\Curl.Networking.UnitLibrary\UdpDatagramChannel.cs:188` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin socket adapter, measured by the Integration run.")]
- `Wire\Ssh\Curl.Ssh.UnitLibrary\Authentication\SystemSshAgentConnector.cs:57` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin named pipe adapter, measured by the Integration run.")]
- `Wire\Ssh\Curl.Ssh.UnitLibrary\Authentication\SystemSshAgentConnector.cs:75` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin Unix socket adapter, measured by the Integration run.")]
- `Wire\Ssh\Curl.Ssh.UnitLibrary\Authentication\WindowsPageantWindow.cs:13` - [ExcludeFromCodeCoverage(Justification = "ADR-0083: a thin Win32 adapter, measured by the Integration run.")]

**2 failing member(s) across 1 production assembly/assemblies.**
