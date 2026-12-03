# DynamicTouch Records By Owner

Records By Owner counts records in user-owned Dataverse tables, grouped by owner. The repository contains an XrmToolBox plugin and a console application.

## XrmToolBox plugin

The plugin uses the active XrmToolBox Dataverse connection. Select one or more users and solutions, choose the entities to count, and click **Count**. The user list can be searched by name or email address; user email addresses are shown in the list. The Active Solution is listed first and selected by default when it is available.

Use **Export to Excel** to save the visible entity totals and selected owners to a two-sheet `.xlsx` workbook. The owner sheet includes user names, email addresses, record counts, and count status.

## Console application

The console application uses interactive Microsoft Entra sign-in and the Dataverse URL supplied at startup.

```powershell
dotnet run --project .\DynamicTouch.RecordsByOwner -- --dataverse-url https://contoso.crm.dynamics.com --tenant-id organizations
```

The console and plugin use the same shared Dataverse catalog and counting worker. The app prompts for a solution, users, and entities. Use `*` to select every item in a list. User search accepts a name or email substring.

## Build

Build the console app with the .NET 10 SDK. Build the XrmToolBox plugin on Windows with the .NET SDK and .NET Framework 4.8 targeting pack:

```powershell
dotnet build .\DynamicTouch.RecordsByOwner.slnx --configuration Release
```

Create the XrmToolBox NuGet package with:

```powershell
.\package-xrmtoolbox.ps1 -Configuration Release
```

The package is written to `artifacts`. It keeps the published NuGet ID `Dynamictouch.RecordCounter` and plugin DLL name `DynamicTouch.RecordCounter.dll` so it can update the existing XrmToolBox listing. The packaging script checks that the package and assembly versions match and that the plugin and its shared library are packaged in the expected locations.

## License

MIT. See [LICENSE](LICENSE).
