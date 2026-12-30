locals {
  # Azure doesn't let this subscription create a SQL server in West US 2
  database_location = "westus3"
}

# The setup guide creates this identity
data "azurerm_user_assigned_identity" "deploy" {
  name                = "dmd-downs-gh-wus2-deploy-id"
  resource_group_name = data.azurerm_resource_group.downs.name
}

resource "azurerm_mssql_server" "downs" {
  name                = "dmd-downs-wus3-sql"
  resource_group_name = data.azurerm_resource_group.downs.name
  location            = local.database_location
  version             = "12.0"
  minimum_tls_version = "1.2"

  azuread_administrator {
    azuread_authentication_only = true
    login_username              = data.azurerm_user_assigned_identity.deploy.name
    object_id                   = data.azurerm_user_assigned_identity.deploy.principal_id
  }
}

# Azure reads 0.0.0.0 as "any connection from inside Azure", including other customers'.
# The server still accepts only Microsoft Entra sign-ins that have an account in it
resource "azurerm_mssql_firewall_rule" "azure_services" {
  name             = "AllowAzureServices"
  server_id        = azurerm_mssql_server.downs.id
  start_ip_address = "0.0.0.0"
  end_ip_address   = "0.0.0.0"
}

# Uses azapi, because azurerm_mssql_database has no setting for the free offer
resource "azapi_resource" "database" {
  type      = "Microsoft.Sql/servers/databases@2023-08-01"
  name      = "dmd-downs-wus3-sqldb"
  parent_id = azurerm_mssql_server.downs.id
  location  = local.database_location

  body = {
    sku = {
      name     = "GP_S_Gen5"
      tier     = "GeneralPurpose"
      family   = "Gen5"
      capacity = 2
    }
    properties = {
      useFreeLimit = true
      # BillOverUsage would charge for use past the free allowance, and can't be switched back
      freeLimitExhaustionBehavior      = "AutoPause"
      minCapacity                      = 0.5
      maxSizeBytes                     = 34359738368
      requestedBackupStorageRedundancy = "Local"
    }
  }

  # Keeps the rest of Azure's answer out of the state
  response_export_values = []
}

resource "azurerm_key_vault" "downs" {
  name                       = "dmd-downs-wus2-kv"
  resource_group_name        = data.azurerm_resource_group.downs.name
  location                   = local.location
  tenant_id                  = data.azurerm_subscription.current.tenant_id
  sku_name                   = "standard"
  rbac_authorization_enabled = true
  # Off, so that the vault can be removed completely
  purge_protection_enabled   = false
  soft_delete_retention_days = 7
}

resource "azurerm_user_assigned_identity" "operations_api" {
  name                = "dmd-downs-ops-wus2-api-id"
  resource_group_name = data.azurerm_resource_group.downs.name
  location            = local.location
}

resource "azurerm_role_assignment" "operations_api_reads_secrets" {
  scope                = azurerm_key_vault.downs.id
  role_definition_name = "Key Vault Secrets User"
  principal_id         = azurerm_user_assigned_identity.operations_api.principal_id
  # The deploy identity may give this role only when the request names this type
  principal_type = "ServicePrincipal"
}
