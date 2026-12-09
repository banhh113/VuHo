# Deploy club operations features

This change adds accounting, inventory movements, discounts, subscription transfer/refund requests, and the admin AI assistant. The SQL Server database is not changed by building the application.

## Before deployment

1. Take and verify a restorable backup of the target SQL Server database.
2. Confirm the connection string points to the intended database and that the application login can apply schema changes.
3. Review `ApplyClubOperationsFeatures.sql`. It is an idempotent EF migration script from `20261207140000_AddUserActivityTracking` through `20261209094300_AddPackagePaymentRefundWorkflow`.
4. Apply the script once using a SQL Server deployment tool, or run the equivalent EF migrations after the backup. Do not use `EnsureCreated` for this existing database.
5. Verify the following migration IDs exist in `__EFMigrationsHistory`:
   - `20261208224226_AddClubOperationsFeatures`
   - `20261208230307_AddOperationalReportingFields`
   - `20261208231500_AddOrderPaidTimestamp`
   - `20261209094300_AddPackagePaymentRefundWorkflow`
6. Deploy the application. Keep `Database:ApplyMigrationsOnStartup` disabled when migrations are applied separately. If it is enabled, treat startup as a schema-changing operation and only do so after an approved backup.

## Post-deployment checks

- Confirm the application starts and its database readiness health check is healthy.
- Confirm the Identity roles remain `Admin`, `Staff`, and `Member`; the migration converts users assigned to `HLV` to `Staff` and retains their user and member rows.
- Confirm staff and member requests to admin-only pages receive an authorization failure.
- Check that a paid order has one outbound stock movement and a cancelled pending order has one matching inbound movement.
- Check that the admin finance ledger shows confirmed payments once, and pending expenses are excluded from approved totals.
- Create a test discount in a non-production environment, verify a pending order reserves it, payment redeems it, and cancellation releases it.
- Exercise pause/transfer requests in a non-production environment and verify approval notifications and audit records.
- Exercise package-payment refund request, Admin approval/rejection, related active subscription cancellation, and audit/notifications in a non-production environment.
- Keep AI credentials in server-side environment configuration (`AISettings__ApiKey`); never place the key in a view or client script.

## Notes

- `PaidAt` is nullable for new orders until payment is confirmed. The migration backfills historical paid/completed orders from `CreatedAt`, which is only a proxy because the old schema did not store the actual payment time.
- Do not roll back the schema after users have created ledger, redemption, or transfer records without first assessing those records and restoring a verified backup.
- The current automated tests use SQLite. Verify SQL Server locking, transaction behavior, and the rendered pages in a staging environment before production rollout.
