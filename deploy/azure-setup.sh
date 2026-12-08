#!/usr/bin/env bash
# CEMS — one-time Azure environment setup (Lesson 10, hybrid path).
# Run in Azure Cloud Shell (Bash):  bash <(curl -sL https://raw.githubusercontent.com/elcalviyes-creator/CEMS/main/deploy/azure-setup.sh)
#
# Creates (in ONE resource group): Azure SQL logical server + FREE serverless database (auto-pause when the
# free limit is used; where the free offer is unavailable an approved Basic database is pre-created),
# Linux Free F1 App Service plan + Web App (.NET 10), production App Service settings,
# SQL firewall rules for the Web App only, a runtime-only SQL user (db_datareader + db_datawriter), and a
# user-assigned identity with GitHub OIDC federation (main branch) scoped to the Web App (Website Contributor).
# Passwords are generated inside this shell, never printed, never committed and never sent to GitHub.
# Safe to re-run: names are remembered in ~/cems-azure.env.
set -euo pipefail

STATE=~/cems-azure.env
[[ -f $STATE ]] && source "$STATE"
ALIAS=${ALIAS:-elian}
LOCATION=${LOCATION:-eastus2}
RG=${RG:-rg-cems-$ALIAS}
SUFFIX=${SUFFIX:-$(openssl rand -hex 3 | cut -c1-5)}
SQL_SERVER=${SQL_SERVER:-cems-sql-$ALIAS-$SUFFIX}
DB=${DB:-cemsdb}
PLAN=${PLAN:-plan-cems-$ALIAS}
APP=${APP:-cems-$ALIAS-$SUFFIX}
IDENTITY=${IDENTITY:-id-cems-github}
REPO=elcalviyes-creator/CEMS
REF=${REF:-main}
REPO_IDS=elcalviyes-creator@231981624/CEMS@1487844536
cat > "$STATE" <<STATEEOF
ALIAS=$ALIAS
LOCATION=$LOCATION
RG=$RG
SUFFIX=$SUFFIX
SQL_SERVER=$SQL_SERVER
DB=$DB
PLAN=$PLAN
APP=$APP
IDENTITY=$IDENTITY
STATEEOF

step() { printf '\n\033[1;36m== %s\033[0m\n' "$*"; }
pw() { echo "$(openssl rand -base64 60 | tr -dc 'A-Za-z0-9' | cut -c1-28)Aa1"; }

step "Subscription"
az account show --query "{name:name, id:id, state:state}" -o table
SUB_NAME=$(az account show --query name -o tsv)
if [[ "$SUB_NAME" != *"Azure for Students"* ]]; then
  echo "The active subscription is '$SUB_NAME', not 'Azure for Students'. Select it with: az account set --subscription \"Azure for Students\""; exit 1
fi
if [[ "$SUB_NAME" == *"Starter"* ]]; then echo "Azure for Students Starter is not supported by this setup."; exit 1; fi
read -r -p "Create the CEMS resources in '$SUB_NAME', region '$LOCATION'? (y/n) " ok; [[ $ok == y ]] || exit 1

for ns in Microsoft.Web Microsoft.Sql Microsoft.ManagedIdentity; do az provider register -n $ns >/dev/null; done

step "Resource group $RG"
az group create -n "$RG" -l "$LOCATION" -o none

ADMIN_USER=cemsadmin
ADMIN_PW=$(pw)
step "Azure SQL logical server $SQL_SERVER"
if az sql server show -g "$RG" -n "$SQL_SERVER" -o none 2>/dev/null; then
  az sql server update -g "$RG" -n "$SQL_SERVER" -p "$ADMIN_PW" -o none   # new one-time admin password for this run
else
  az sql server create -g "$RG" -n "$SQL_SERVER" -l "$LOCATION" -u "$ADMIN_USER" -p "$ADMIN_PW" --minimal-tls-version 1.2 -o none
fi
# Lets you open the database in the portal Query editor with your own Microsoft account (no SQL password needed).
ME_OID=$(az ad signed-in-user show --query id -o tsv 2>/dev/null || true)
ME_UPN=$(az ad signed-in-user show --query userPrincipalName -o tsv 2>/dev/null || true)
if [[ -n "$ME_OID" ]]; then az sql server ad-admin create -g "$RG" -s "$SQL_SERVER" -u "$ME_UPN" -i "$ME_OID" -o none || echo "(Entra admin not set — optional)"; fi

step "FREE Azure SQL database $DB (auto-pause when the monthly free limit is reached)"
if ! az sql db show -g "$RG" -s "$SQL_SERVER" -n "$DB" -o none 2>/dev/null; then
  az sql db create -g "$RG" -s "$SQL_SERVER" -n "$DB" -e GeneralPurpose -f Gen5 -c 2 --compute-model Serverless \
    --use-free-limit true --free-limit-exhaustion-behavior AutoPause --backup-storage-redundancy Local -o none
fi
az sql db show -g "$RG" -s "$SQL_SERVER" -n "$DB" --query "{sku:currentSku.name, freeLimit:useFreeLimit, whenExhausted:freeLimitExhaustionBehavior}" -o table

step "Temporary firewall rule for this Cloud Shell (removed at the end)"
MYIP=$(curl -s https://api.ipify.org)
az sql server firewall-rule create -g "$RG" -s "$SQL_SERVER" -n cloudshell-temp --start-ip-address "$MYIP" --end-ip-address "$MYIP" -o none

step "Apply reviewed EF Core migrations (idempotent script from the repository)"
curl -sSL "https://raw.githubusercontent.com/$REPO/$REF/deploy/cems-idempotent.sql" -o /tmp/cems-idempotent.sql
if ! command -v sqlcmd >/dev/null 2>&1; then
  echo "installing go-sqlcmd (Microsoft) into ~/bin ..."
  mkdir -p ~/bin
  curl -sSL https://github.com/microsoft/go-sqlcmd/releases/latest/download/sqlcmd-linux-amd64.tar.bz2 | tar -xj -C ~/bin sqlcmd
  export PATH="$HOME/bin:$PATH"
fi
sqlcmd --version | head -1
export SQLCMDPASSWORD="$ADMIN_PW"
SQLCMD="sqlcmd -S tcp:$SQL_SERVER.database.windows.net,1433 -d $DB -U $ADMIN_USER -b"
for i in 1 2 3 4 5 6 7 8; do $SQLCMD -Q "SELECT 1" >/dev/null 2>&1 && break; echo "waiting for SQL (resume/firewall)..."; sleep 15; done
$SQLCMD -i /tmp/cems-idempotent.sql >/dev/null
$SQLCMD -Q "SET NOCOUNT ON; SELECT MigrationId FROM __EFMigrationsHistory ORDER BY MigrationId;"

step "Runtime-only SQL user cems_runtime (read/write data, no schema rights)"
RUNTIME_PW=$(pw)
$SQLCMD -Q "IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = 'cems_runtime') CREATE USER [cems_runtime] WITH PASSWORD = '$RUNTIME_PW'; ELSE ALTER USER [cems_runtime] WITH PASSWORD = '$RUNTIME_PW'; ALTER ROLE db_datareader ADD MEMBER [cems_runtime]; ALTER ROLE db_datawriter ADD MEMBER [cems_runtime];"
unset SQLCMDPASSWORD ADMIN_PW

step "Free F1 Linux plan + Web App $APP (.NET 10)"
PLAN=plan-cems-$ALIAS-linux
az appservice plan show -g "$RG" -n "$PLAN" -o none 2>/dev/null || \
  az appservice plan create -g "$RG" -n "$PLAN" -l "$LOCATION" --sku F1 --is-linux -o none
RUNTIME=$(az webapp list-runtimes --os-type linux -o tsv 2>/dev/null | tr '\t' '\n' | grep -iE '^dotnetcore[:|]10' | head -1 || true)
RUNTIME=${RUNTIME:-DOTNETCORE:10.0}
echo "runtime: $RUNTIME"
if ! az webapp show -g "$RG" -n "$APP" -o none 2>/dev/null; then
  az webapp create -g "$RG" -p "$PLAN" -n "$APP" --runtime "$RUNTIME" -o none
fi
az webapp update -g "$RG" -n "$APP" --https-only true -o none
az webapp config set -g "$RG" -n "$APP" --ftps-state Disabled --min-tls-version 1.2 --http20-enabled true -o none
CONN="Server=tcp:$SQL_SERVER.database.windows.net,1433;Initial Catalog=$DB;User ID=cems_runtime;Password=$RUNTIME_PW;Encrypt=True;TrustServerCertificate=False;Connection Timeout=60;"
az webapp config appsettings set -g "$RG" -n "$APP" -o none --settings \
  ASPNETCORE_ENVIRONMENT=Production \
  TZ=America/Puerto_Rico \
  "ConnectionStrings__DefaultConnection=$CONN"
unset CONN RUNTIME_PW

step "SQL firewall: allow only the Web App outbound addresses"
for ip in $(az webapp show -g "$RG" -n "$APP" --query possibleOutboundIpAddresses -o tsv | tr ',' ' '); do
  az sql server firewall-rule create -g "$RG" -s "$SQL_SERVER" -n "webapp-${ip//./-}" --start-ip-address "$ip" --end-ip-address "$ip" -o none
done
az sql server firewall-rule delete -g "$RG" -s "$SQL_SERVER" -n cloudshell-temp -o none

step "GitHub OIDC identity (main branch only, scoped to this Web App)"
az identity create -g "$RG" -n "$IDENTITY" -l "$LOCATION" -o none
CLIENT_ID=$(az identity show -g "$RG" -n "$IDENTITY" --query clientId -o tsv)
PRINCIPAL_ID=$(az identity show -g "$RG" -n "$IDENTITY" --query principalId -o tsv)
for subject in "repo:$REPO:ref:refs/heads/main" "repo:$REPO_IDS:ref:refs/heads/main"; do
  name="github-main-$(echo "$subject" | md5sum | cut -c1-8)"
  az identity federated-credential show -g "$RG" --identity-name "$IDENTITY" -n "$name" -o none 2>/dev/null || \
  az identity federated-credential create -g "$RG" --identity-name "$IDENTITY" -n "$name" \
    --issuer https://token.actions.githubusercontent.com --subject "$subject" --audiences api://AzureADTokenExchange -o none
done
WEBAPP_ID=$(az webapp show -g "$RG" -n "$APP" --query id -o tsv)
ASSIGNED=no
for i in 1 2 3 4 5 6; do
  if az role assignment create --assignee-object-id "$PRINCIPAL_ID" --assignee-principal-type ServicePrincipal \
    --role "Website Contributor" --scope "$WEBAPP_ID" -o none 2>/dev/null; then ASSIGNED=yes; break; fi
  echo "waiting for identity to propagate..."; sleep 15
done
[[ $ASSIGNED == yes ]] || { echo "Role assignment failed: your account needs permission to assign roles on the Web App."; exit 1; }

step "DONE — send these four lines to Claude (they are identifiers, not passwords)"
echo "AZURE_CLIENT_ID=$CLIENT_ID"
echo "AZURE_TENANT_ID=$(az account show --query tenantId -o tsv)"
echo "AZURE_SUBSCRIPTION_ID=$(az account show --query id -o tsv)"
echo "AZURE_WEBAPP_NAME=$APP"
echo
echo "Site URL (after the first deployment): https://$APP.azurewebsites.net"
