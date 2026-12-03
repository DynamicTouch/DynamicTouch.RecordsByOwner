# Owner record count and relationship analyser

Count records in user-owned Dataverse tables, browse matching records, and preview the impact of an owner change. This repository contains the DynamicTouch XrmToolBox plugin and the Records By Owner console application.

## What's new in 2.1.1 · 3 December 2026

This update brings together the changes from 26 November through 3 December 2026.

- **Find users and solutions.** Search users by name or email and solutions by their display name. Search keeps existing selections. When available, Active Solution appears first and is selected by default.
- **Follow live counts.** The grid updates as Dataverse batches return. The highest counts appear first by default, and clicking **Logical name** or **Count** changes the sort order. A progress bar and status above the grid show the counting progress and disappear when the run ends. The native XrmToolBox loading panel displays **Counting records…** during the run.
- **Browse matching records.** Select a table row to open the record list. It starts with 20 records and supports paging. When several owners are selected, the list can show all of them or one at a time. Double-click a record to open it in Dynamics.
- **Preview owner changes.** The tree shows the table's cascading **Assign** relationships until you select a record. For a selected record, the tree puts that record at the top and shows the related records matched by the configured rules. Each related record appears once. The preview displays up to 20 related records, flags additional matches, and shows a message if no relevant records were found. **Table overview** clears the record selection. The preview uses the active connection's read permissions and makes no ownership changes.
- **Export and identify the tool.** Export table totals and per-owner results to a two-sheet Excel workbook. The plugin now appears as **Owner record count and relationship analyser**, with a new logo, an updated description, and icons for the toolbar and record navigation.
- **Updated runtime and packaging.** The Windows plugin targets .NET Framework 4.8 and references XrmToolBox 1.2025.10.74. The .NET 10 console app uses interactive Microsoft Entra sign-in and shares the Dataverse catalog and counting logic with the plugin.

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

## Publish an XrmToolBox update

1. Build the Release package as shown above and smoke-test it on a Windows XrmToolBox installation. Check the tool icon and description, a count, record paging, an impact preview, and an Excel export.
2. Make the release source, README, and icon URL available in the public GitHub repository. Then upload `artifacts/Dynamictouch.RecordCounter.2.1.1.nupkg` using an account authorized for the existing [NuGet package](https://www.nuget.org/packages/Dynamictouch.RecordCounter/). [NuGet publishing instructions](https://learn.microsoft.com/en-us/nuget/nuget-org/publish-a-package)
3. After NuGet indexes the package, sign in to the XrmToolBox portal as the tool owner and check the existing **Owner record count** listing for the new version, description, icon, and release notes. The package ID is already registered. If the new version is missing or requires validation, follow up through the portal for that listing. [XrmToolBox listing](https://www.xrmtoolbox.com/plugins/Dynamictouch.RecordCounter/) · [Tool Library publishing guide](https://www.xrmtoolbox.com/documentation/for-developers/deploy-your-plugin-in-plugins-store/) · [Validation checklist](https://www.xrmtoolbox.com/documentation/for-developers/deploy-your-plugin-in-plugins-store/plugin-validation-check-list/)

## License

MIT. See [LICENSE](LICENSE).
