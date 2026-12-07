# SQL Server BACPAC backup and restore

`Backup-SqlServer.ps1` exports the configured database with SqlPackage. Run it
daily; run it with `-Weekly` for the weekly snapshot. It retains the newest
seven daily and four weekly BACPAC files. Set `SQL_CONNECTION_STRING` and, if
needed, `CLBVO_BACKUP_DIR` in the scheduler environment. Never put credentials
in the script or commit backup files.

## Restore procedure

1. Select the required `.bacpac` and copy it to a protected operator workstation.
   BACPAC files contain application data; restrict access and encrypt storage
   and transfers according to the organization's data policy.
2. Restore to a new, empty database first. Do not import over Production.
3. Use SqlPackage, substituting a target connection string that names the
   isolated restore database:

   ```powershell
   SqlPackage.exe /Action:Import /SourceFile:"C:\secure-backups\daily_YYYYMMDD_HHMMSS.bacpac" /TargetConnectionString:"Server=YOUR_SERVER;Database=CLBVo_Restore;User Id=YOUR_USER;Password=YOUR_PASSWORD;Encrypt=True;TrustServerCertificate=True;"
   ```

4. Validate the restored schema and representative records in isolation. For a
   disaster recovery event, obtain approval before directing application
   traffic to the restored database.
5. Apply pending EF Core migrations only after a fresh BACPAC has been taken
   and the deployment plan has been reviewed. Prefer validating the restore and
   migration against Staging before Production.

An export is not a substitute for SQL Server transaction-log backups or a
point-in-time recovery plan where those are required. Schedule and monitor this
script from a secured host with SqlPackage installed.
