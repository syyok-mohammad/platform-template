# Database scripts

Idempotent migration scripts for DBAs who apply changes by hand, one folder per engine. Generate them from the migrations
(run in `backend/`; repeat for every module and engine you use):

```powershell
dotnet tool restore
dotnet ef migrations script --idempotent `
  --project src/Modules/Platform/Skeleton.Modules.Platform.Migrations.SqlServer `
  --startup-project src/Modules/Platform/Skeleton.Modules.Platform.Migrations.SqlServer `
  --output ../deploy/sql/sqlserver/platform.sql
```

Alternatively the API applies them itself: `dotnet Skeleton.Api.dll migrate` (a pipeline step, before the new version starts).
