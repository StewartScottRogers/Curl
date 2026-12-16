# Microsoft's SDK image already holds the SDK, PowerShell and the ICU libraries .NET needs.
# "10.0" moves to each new 10.0 SDK; global.json rolls forward to it.
FROM mcr.microsoft.com/dotnet/sdk:10.0 AS sdk
RUN mkdir -p /out/usr/share /out/usr/bin /out/usr/lib/x86_64-linux-gnu \
    && cp -a /usr/share/dotnet /usr/share/powershell /out/usr/share/ \
    && ln -s /usr/share/dotnet/dotnet /out/usr/bin/dotnet \
    && ln -s /usr/share/powershell/pwsh /out/usr/bin/pwsh \
    && cp -a /usr/lib/x86_64-linux-gnu/libicu*.so.* /out/usr/lib/x86_64-linux-gnu/
COPY gitconfig /out/etc/gitconfig

FROM scratch
COPY --from=sdk /out/ /
ENV DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1 POWERSHELL_TELEMETRY_OPTOUT=1
