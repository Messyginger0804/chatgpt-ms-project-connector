# G0.2: native Microsoft Project save/reopen probe (#5)

**Implemented; live verification pending.** No SDK or mock proves native MPP
generation. This is a supervised, single-use probe, not the production worker.

## Run on the Windows laptop

Use the owner-selected Windows laptop over the existing private network. Tailscale
connectivity alone does not provide a desktop or remote shell. The SSH check
from the development host timed out; no access settings were changed.

1. Copy this directory to the laptop using an existing approved transfer method.
   Use the source revision under review; unpublished local changes are not included in a remote clone.
2. Log into the Windows desktop. Confirm Project desktop is installed, activated,
   licensed for this test, and has completed first-run setup. Assume latest stable
   for planning, but record actual Windows build and Project About details,
   including application architecture and recipient version.
3. Save and close every existing Project window yourself. Do not launch/open or
   interact with other Project documents while the probe runs. It refuses to run
   if `WINPROJ` already exists, and requires confirmation of the new blank instance.
4. Install/use the .NET 10 SDK, then in a normal desktop PowerShell terminal:

   ```powershell
   dotnet build .\NativeMpp.csproj -c Release
   dotnet run --project .\NativeMpp.csproj -c Release --no-build -- --interactive
   $LASTEXITCODE
   ```

5. Type `RUN`, inspect the new blank Project window, then type `OWNED` only if it
   belongs to this probe. Success exits 0 and prints the output directory under
   `%LOCALAPPDATA%\DfwscNativeMppProbe\<random-id>`. Other exits mean no acceptance.
6. Inspect the reopened read-only `probe.mpp`: exactly two one-hour automatically
   scheduled tasks, with a zero-lag finish-to-start dependency. Keep `evidence.json`,
   record manual results and open the MPP in the recipient's Project version.
   Post sanitized evidence on #5 before closing it; don't post unrelated files.

## Safety and recovery

The probe uses a session mutex, checks for pre-existing processes/documents,
creates a unique output directory, and verifies the active path before closing
or reopening. Operator supervision is required to avoid races with manual use.
It never attaches through a running-object lookup, calls Quit, kills a process,
opens supplied files, or deletes outputs. It leaves Project open for inspection.
The 120-second watchdog exits **only the probe**, leaving Project and partial
files untouched; dismiss dialogs and recover manually. On failure/timeout, do not
count any partial MPP as passed. Save your work before any subsequent retry.

References: repository snapshots for FileNew, FileSaveAs, FileOpenEx and Calculate;
[dependency API](https://learn.microsoft.com/en-us/office/vba/api/project.taskdependencies.add),
[link values](https://learn.microsoft.com/en-us/office/vba/api/project.pjtasklinktype),
[close API](https://learn.microsoft.com/en-us/office/vba/api/project.application.filecloseex).
