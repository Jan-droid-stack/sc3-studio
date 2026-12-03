# Getting started

Needs Windows 11 and the .NET 10 SDK. Run from the repository root in PowerShell.

```powershell
dotnet build SC3Studio.slnx -c Debug
```

```powershell
dotnet test SC3Studio.slnx -c Debug
```

```powershell
dotnet run --project .\src\SC3Studio.App\SC3Studio.App.csproj
```

The app is currently an empty window. For hardware data, use the [Diagnostic Utility](Diagnostic%20Utility.md). The mock backend lets the app run without an SC3.

[Home](../SC3%20Studio.md) · [README](../README.md) · [System map](../Engineering/System%20Map.md)
