# Next Queue database deployment

Run the scripts against SQL Server 2022 or later in this order. The first script
is run against `master` and creates `NextQueue`; the remaining scripts are run
against `NextQueue`.

1. `000_DATABASE_OPTIONS.sql`
2. `001_APPLICATION_SCHEMA.sql`
3. `002_TICKER_SCHEMA.sql`
4. `003_SECURITY_EXTENSION.sql`
5. `010_FUNCTIONS_AND_VIEWS.sql`
6. `020_QUEUE_PROCEDURES.sql`
7. `025_REFERENCE_SEED.sql`
8. `030_ROLES_AND_GRANTS.sql`

On Windows, `Deploy.ps1` performs this ordering:

```powershell
.\database\Deploy.ps1 -Server "localhost"
```

`090_LOAD_TEST_REPORT.sql` is a post-test report and is not part of deployment.

The `001` and `002` files are idempotent scripts generated from the two EF Core
migration contexts. Functions, views, and procedures use `CREATE OR ALTER`.

Map each direct producer database login to an enabled API client:

```sql
INSERT [AUTH].[PRODUCER_DATABASE_PRINCIPAL]
    ([DATABASE_PRINCIPAL_NAME], [API_CLIENT_ID])
VALUES
    (N'MY_DOMAIN\MY_PRODUCER_SERVICE$', '00000000-0000-0000-0000-000000000000');

ALTER ROLE [NQ_SQL_PRODUCER] ADD MEMBER [MY_DOMAIN\MY_PRODUCER_SERVICE$];
```

Never grant direct table access to producer identities.
