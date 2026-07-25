#!/usr/bin/env bash
set -euo pipefail

SQLCMD=/opt/mssql-tools18/bin/sqlcmd
if [[ ! -x "$SQLCMD" ]]; then SQLCMD=/opt/mssql-tools/bin/sqlcmd; fi

echo "Applying 000_DATABASE_OPTIONS.sql"
"$SQLCMD" -S sqlserver,1433 -U sa -P "$MSSQL_SA_PASSWORD" -C -b -d master \
  -i /database/000_DATABASE_OPTIONS.sql

for file in \
  /database/001_APPLICATION_SCHEMA.sql \
  /database/002_TICKER_SCHEMA.sql \
  /database/003_SECURITY_EXTENSION.sql \
  /database/010_FUNCTIONS_AND_VIEWS.sql \
  /database/020_QUEUE_PROCEDURES.sql \
  /database/025_REFERENCE_SEED.sql \
  /database/030_ROLES_AND_GRANTS.sql
do
  echo "Applying $(basename "$file")"
  "$SQLCMD" -S sqlserver,1433 -U sa -P "$MSSQL_SA_PASSWORD" -C -b -d NextQueue -i "$file"
done
