# Publishes the CLI tool (framework-dependent) for the main platforms
# into blob/bin/Release, zipping each output.
dotnet build -c Release

foreach ($rid in @("win-x64", "linux-x64", "osx-x64", "osx-arm64")) {
    dotnet publish .\blob\blob.csproj -c Release -r $rid --self-contained false
    Compress-Archive -Path ".\blob\bin\Release\net11.0\$rid\publish\*" `
        -DestinationPath ".\blob\bin\Release\blob-$rid.zip" -Force
}
