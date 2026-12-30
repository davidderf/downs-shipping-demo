# The mock providers create nothing and need no Azure access

mock_provider "azurerm" {
  source = "./tests/mocks"
}

mock_provider "azapi" {}

override_data {
  target = data.azurerm_resource_group.downs
  values = {
    name     = "test-rg"
    location = "eastus"
  }
}

variables {
  resource_group_name = "test-rg"
  budget_alert_email  = "pat@example.com"
}

run "names_and_places" {
  assert {
    condition = [
      azurerm_mssql_server.downs.name,
      azapi_resource.database.name,
      azurerm_key_vault.downs.name,
      azurerm_user_assigned_identity.operations_api.name,
      ] == [
      "dmd-downs-wus3-sql",
      "dmd-downs-wus3-sqldb",
      "dmd-downs-wus2-kv",
      "dmd-downs-ops-wus2-api-id",
    ]
    error_message = "Every resource must have its name from the design."
  }

  assert {
    condition     = azurerm_mssql_server.downs.location == "westus3" && azapi_resource.database.location == "westus3"
    error_message = "The database must be in West US 3, because Azure refuses it in West US 2."
  }

  assert {
    condition     = azurerm_key_vault.downs.location == "westus2" && azurerm_user_assigned_identity.operations_api.location == "westus2"
    error_message = "The vault and the API's identity must be in West US 2."
  }

  assert {
    condition = alltrue([
      for resource_group in [
        azurerm_mssql_server.downs.resource_group_name,
        azurerm_key_vault.downs.resource_group_name,
        azurerm_user_assigned_identity.operations_api.resource_group_name,
      ] : resource_group == "test-rg"
    ])
    error_message = "Everything must be in the supplied resource group."
  }
}

run "database_server" {
  assert {
    condition     = azurerm_mssql_server.downs.azuread_administrator[0].azuread_authentication_only
    error_message = "The server must refuse usernames and passwords."
  }

  assert {
    condition     = azurerm_mssql_server.downs.administrator_login_password == null && azurerm_mssql_server.downs.administrator_login_password_wo_version == null
    error_message = "The server must have no password."
  }

  assert {
    condition     = azurerm_mssql_server.downs.minimum_tls_version == "1.2"
    error_message = "The server must refuse connections older than TLS 1.2."
  }

  assert {
    condition     = data.azurerm_user_assigned_identity.deploy.resource_group_name == "test-rg"
    error_message = "The deploy identity must be looked up in the supplied resource group."
  }

  assert {
    condition = [
      azurerm_mssql_server.downs.azuread_administrator[0].login_username,
      azurerm_mssql_server.downs.azuread_administrator[0].object_id,
    ] == ["dmd-downs-gh-wus2-deploy-id", "00000000-0000-0000-0000-00000000000b"]
    error_message = "The administrator must be the deploy identity, by its principal ID and not its client ID."
  }

  assert {
    condition = [
      azurerm_mssql_firewall_rule.azure_services.server_id == azurerm_mssql_server.downs.id,
      azurerm_mssql_firewall_rule.azure_services.start_ip_address,
      azurerm_mssql_firewall_rule.azure_services.end_ip_address,
    ] == [true, "0.0.0.0", "0.0.0.0"]
    error_message = "The firewall must let in only connections from Azure."
  }

  assert {
    condition = length(regexall("resource \"azurerm_mssql_firewall_rule\"", join("\n", [
      for name in fileset(path.module, "*.tf") : file("${path.module}/${name}")
    ]))) == 1
    error_message = "The server must have only one firewall rule."
  }
}

run "database" {
  assert {
    condition     = azapi_resource.database.type == "Microsoft.Sql/servers/databases@2023-08-01" && azapi_resource.database.parent_id == azurerm_mssql_server.downs.id
    error_message = "The database must be on the server."
  }

  assert {
    condition     = azapi_resource.database.body.properties.useFreeLimit && azapi_resource.database.body.properties.freeLimitExhaustionBehavior == "AutoPause"
    error_message = "The database must use the free offer, and pause instead of charging when the allowance runs out."
  }

  assert {
    condition = [
      azapi_resource.database.body.sku.name,
      azapi_resource.database.body.sku.tier,
      azapi_resource.database.body.sku.family,
      azapi_resource.database.body.sku.capacity,
      azapi_resource.database.body.properties.minCapacity,
      azapi_resource.database.body.properties.maxSizeBytes,
      azapi_resource.database.body.properties.requestedBackupStorageRedundancy,
    ] == ["GP_S_Gen5", "GeneralPurpose", "Gen5", 2, 0.5, 34359738368, "Local"]
    error_message = "The database must be serverless General Purpose with 0.5 to 2 vCores, 32 GB and backups in the same region."
  }

  assert {
    condition     = length(azapi_resource.database.response_export_values) == 0
    error_message = "The state must not keep what Azure returns about the database."
  }
}

run "key_vault" {
  assert {
    condition     = azurerm_key_vault.downs.sku_name == "standard" && azurerm_key_vault.downs.tenant_id == "00000000-0000-0000-0000-00000000000e"
    error_message = "The vault must be on the Standard tier, in the subscription's tenant."
  }

  assert {
    condition     = azurerm_key_vault.downs.rbac_authorization_enabled
    error_message = "Only Azure roles may give access to the vault."
  }

  assert {
    condition     = azurerm_key_vault.downs.purge_protection_enabled == false && azurerm_key_vault.downs.soft_delete_retention_days == 7
    error_message = "It must be possible to remove the vault fully, and a deleted vault must be kept for only 7 days."
  }
}

run "operations_api_access" {
  assert {
    condition = [
      azurerm_role_assignment.operations_api_reads_secrets.role_definition_name,
      azurerm_role_assignment.operations_api_reads_secrets.scope,
      azurerm_role_assignment.operations_api_reads_secrets.principal_id,
      azurerm_role_assignment.operations_api_reads_secrets.principal_type,
      ] == [
      "Key Vault Secrets User",
      azurerm_key_vault.downs.id,
      "00000000-0000-0000-0000-00000000000d",
      "ServicePrincipal",
    ]
    error_message = "The API may only read secrets, and only in this vault."
  }

  assert {
    condition = length(regexall("resource \"azurerm_role_assignment\"", join("\n", [
      for name in fileset(path.module, "*.tf") : file("${path.module}/${name}")
    ]))) == 1
    error_message = "Terraform must give out only one role."
  }

  assert {
    condition     = azurerm_linux_web_app.operations_api.identity[0].type == "UserAssigned" && azurerm_linux_web_app.operations_api.identity[0].identity_ids == toset([azurerm_user_assigned_identity.operations_api.id])
    error_message = "The API must have only its own identity."
  }
}

run "outputs" {
  assert {
    condition = {
      database_server   = output.database_server
      database_name     = output.database_name
      api_identity_name = output.api_identity_name
      } == {
      database_server   = "database.example.com"
      database_name     = "dmd-downs-wus3-sqldb"
      api_identity_name = "dmd-downs-ops-wus2-api-id"
    }
    error_message = "The database config relies on these values."
  }

  assert {
    condition     = nonsensitive(output.api_identity_client_id) == "00000000-0000-0000-0000-00000000000c"
    error_message = "The database config needs the API identity's client ID, not its principal ID."
  }

  assert {
    condition     = issensitive(output.api_identity_client_id)
    error_message = "Terraform must not show the client ID, because the workflow logs are public."
  }
}
