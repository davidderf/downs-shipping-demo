# Made-up values for what Azure would return. The test files share them

mock_data "azurerm_subscription" {
  defaults = {
    id        = "/subscriptions/00000000-0000-0000-0000-000000000000"
    tenant_id = "00000000-0000-0000-0000-00000000000e"
  }
}

mock_resource "azurerm_service_plan" {
  defaults = {
    id = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/test-rg/providers/Microsoft.Web/serverFarms/test-asp"
  }
}

mock_resource "azurerm_linux_web_app" {
  defaults = {
    default_hostname = "api.example.com"
  }
}

mock_resource "azurerm_container_app_environment" {
  defaults = {
    id             = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/test-rg/providers/Microsoft.App/managedEnvironments/test-cae"
    default_domain = "environment.example.com"
  }
}

mock_data "azurerm_user_assigned_identity" {
  defaults = {
    client_id    = "00000000-0000-0000-0000-00000000000a"
    principal_id = "00000000-0000-0000-0000-00000000000b"
  }
}

mock_resource "azurerm_user_assigned_identity" {
  defaults = {
    id           = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/test-rg/providers/Microsoft.ManagedIdentity/userAssignedIdentities/test-id"
    client_id    = "00000000-0000-0000-0000-00000000000c"
    principal_id = "00000000-0000-0000-0000-00000000000d"
  }
}

mock_resource "azurerm_mssql_server" {
  defaults = {
    id                          = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/test-rg/providers/Microsoft.Sql/servers/test-sql"
    fully_qualified_domain_name = "database.example.com"
  }
}

mock_resource "azurerm_key_vault" {
  defaults = {
    id        = "/subscriptions/00000000-0000-0000-0000-000000000000/resourceGroups/test-rg/providers/Microsoft.KeyVault/vaults/test-kv"
    vault_uri = "https://vault.example.com/"
  }
}
