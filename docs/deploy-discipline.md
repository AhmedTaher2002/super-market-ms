# Deploying to the live host

Three outages in one day, all the same shape: a manual step on the host done from the wrong copy or in the wrong
order. These rules exist because of that.

## Configuration files: the host's own file is the only source

1. **Download the host's current file first** and keep the download:
   `/wwwroot/appsettings.Production.json` and `/wwwroot/web.config`. That download is the baseline.
2. Change exactly one flag in that downloaded file.
3. Upload that file, then verify the site is up before doing anything else.
4. **Never upload a configuration file from the publish output.** `dotnet publish` writes `appsettings.json` and
   `appsettings.Development.json` with placeholder connection strings and a different signing key. Uploading one of
   those as `appsettings.Production.json` takes the site down and looks like a database failure.

The live file and the deploy copy should differ in exactly the key being changed, and in nothing else. Check that with
a key-by-key comparison before uploading, not by eye.

## Schema changes: prove, apply once, read the health check

1. Prove the migration somewhere that is not his database first.
2. Apply it once, with `Database:AutoMigrate` on for that single boot.
3. Read `/health/ready` until it reports `pending: []`, then turn AutoMigrate off, recycle, and read it again.
4. Only then call it live. If the app does not come up, read `/wwwroot/logs/stdout_<timestamp>.log` - do not retry
   blind, and do not try a different migration to see if it helps.

## What "live" means

The served bundle must carry the change: read the hashed asset name out of the live `index.html`, fetch that file, and
confirm the new string or rule is inside it. A 200 from the site proves nothing about a deploy.

## Rollback

Every deploy has a rollback that is one commit: publish that commit from a clean worktree and upload its DLLs with the
same offline-page procedure. Know the commit before you start.
