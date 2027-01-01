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

run "hosting" {
  assert {
    condition = [
      azurerm_service_plan.downs.name,
      azurerm_linux_web_app.operations_api.name,
      azurerm_container_app_environment.downs.name,
      azurerm_container_app.operations_web.name,
      azurerm_consumption_budget_subscription.downs.name,
      ] == [
      "dmd-downs-wus2-asp",
      "dmd-downs-ops-wus2-api-as",
      "dmd-downs-wus2-cae",
      "dmd-downs-ops-wus2-web-ca",
      "dmd-downs-budget",
    ]
    error_message = "Every resource must have its name from the design."
  }

  assert {
    condition = alltrue([
      for location in [
        azurerm_service_plan.downs.location,
        azurerm_linux_web_app.operations_api.location,
        azurerm_container_app_environment.downs.location,
      ] : location == "westus2"
    ])
    error_message = "Everything must be in West US 2, even if the resource group is not."
  }

  assert {
    condition = alltrue([
      for resource_group in [
        azurerm_service_plan.downs.resource_group_name,
        azurerm_linux_web_app.operations_api.resource_group_name,
        azurerm_container_app_environment.downs.resource_group_name,
        azurerm_container_app.operations_web.resource_group_name,
      ] : resource_group == "test-rg"
    ])
    error_message = "Everything must be in the supplied resource group."
  }
}

run "operations_api" {
  assert {
    condition     = azurerm_service_plan.downs.os_type == "Linux" && azurerm_service_plan.downs.sku_name == "F1"
    error_message = "The App Service plan must be Linux on the Free tier."
  }

  assert {
    condition     = azurerm_linux_web_app.operations_api.https_only
    error_message = "The API must allow only HTTPS."
  }

  assert {
    condition     = !azurerm_linux_web_app.operations_api.site_config[0].always_on
    error_message = "The Free tier doesn't allow Always On."
  }

  assert {
    condition     = !azurerm_linux_web_app.operations_api.ftp_publish_basic_authentication_enabled && !azurerm_linux_web_app.operations_api.webdeploy_publish_basic_authentication_enabled
    error_message = "Password-based publishing must be off."
  }

  assert {
    condition     = azurerm_linux_web_app.operations_api.site_config[0].ftps_state == "Disabled"
    error_message = "FTP must be off."
  }

  assert {
    condition     = azurerm_linux_web_app.operations_api.site_config[0].application_stack[0].dotnet_version == "10.0"
    error_message = "The API must run on .NET 10."
  }

  assert {
    condition = azurerm_linux_web_app.operations_api.app_settings == tomap({
      ASPNETCORE_FORWARDEDHEADERS_ENABLED = "true"
      ConnectionStrings__Downs            = "Server=tcp:database.example.com,1433;Database=dmd-downs-wus3-sqldb;Authentication=Active Directory Managed Identity;User ID=00000000-0000-0000-0000-00000000000c;Encrypt=True"
      KeyVault__Address                   = "https://vault.example.com/"
      KeyVault__IdentityClientId          = "00000000-0000-0000-0000-00000000000c"
      PortalOrigin                        = "https://dmd-downs-ops-wus2-web-ca.environment.example.com"
      WEBSITE_RUN_FROM_PACKAGE            = "1"
    })
    error_message = "The API must have exactly these settings. It reaches the database and Key Vault as its own identity."
  }

  assert {
    condition     = length(regexall("(?i)password|pwd", azurerm_linux_web_app.operations_api.app_settings["ConnectionStrings__Downs"])) == 0
    error_message = "The connection string must have no password."
  }

  assert {
    condition = alltrue([
      for name in keys(azurerm_linux_web_app.operations_api.app_settings) :
      length(regexall("(?i)SigningKey|EncryptionKey|ApiKey", name)) == 0
    ])
    error_message = "Keys must be in Key Vault, because the pull request preview can read the API's settings."
  }
}

run "operations_web" {
  assert {
    condition     = azurerm_container_app.operations_web.revision_mode == "Single"
    error_message = "Only one version may be live at a time."
  }

  assert {
    condition     = azurerm_container_app.operations_web.template[0].min_replicas == 0 && azurerm_container_app.operations_web.template[0].max_replicas == 1
    error_message = "The Operations web must run 0 to 1 copies to stay in the free allowance."
  }

  assert {
    condition     = azurerm_container_app.operations_web.template[0].container[0].cpu == 0.25 && azurerm_container_app.operations_web.template[0].container[0].memory == "0.5Gi"
    error_message = "The Operations web must use 0.25 vCPU and 0.5 GiB."
  }

  assert {
    condition     = azurerm_container_app.operations_web.template[0].container[0].image == "ghcr.io/davidderf/downs-operations-web:setup"
    error_message = "The first version must be the image that the setup guide publishes."
  }

  assert {
    condition     = { for setting in azurerm_container_app.operations_web.template[0].container[0].env : setting.name => setting.value } == { API_BASE_URL = "https://api.example.com" }
    error_message = "The Operations web must call the API's HTTPS address."
  }

  assert {
    condition     = azurerm_container_app.operations_web.ingress[0].external_enabled && azurerm_container_app.operations_web.ingress[0].target_port == 8080
    error_message = "The Operations web must be public and send visitors to port 8080."
  }

  assert {
    condition     = azurerm_container_app.operations_web.ingress[0].allow_insecure_connections == false
    error_message = "HTTP must be redirected to HTTPS."
  }

  assert {
    condition     = azurerm_container_app_environment.downs.logs_destination == null && azurerm_container_app_environment.downs.log_analytics_workspace_id == null
    error_message = "Logs must not be stored, because storing them costs money."
  }

  assert {
    condition     = [for profile in azurerm_container_app_environment.downs.workload_profile : profile.workload_profile_type] == ["Consumption"]
    error_message = "The environment must have only the Consumption profile, because the others cost money."
  }

  assert {
    condition     = azurerm_container_app.operations_web.workload_profile_name == "Consumption"
    error_message = "The Operations web must run on the Consumption profile."
  }
}

run "budget" {
  assert {
    condition     = azurerm_consumption_budget_subscription.downs.subscription_id == "/subscriptions/00000000-0000-0000-0000-000000000000"
    error_message = "The budget must cover the whole subscription."
  }

  assert {
    condition     = azurerm_consumption_budget_subscription.downs.amount == 5 && azurerm_consumption_budget_subscription.downs.time_grain == "Monthly"
    error_message = "The budget must be 5 a month."
  }

  assert {
    condition     = endswith(azurerm_consumption_budget_subscription.downs.time_period[0].start_date, "-01T00:00:00Z")
    error_message = "Azure requires the budget to start on the first day of a month."
  }

  assert {
    condition = toset([
      for notification in azurerm_consumption_budget_subscription.downs.notification :
      join(" ", [notification.threshold_type, notification.threshold, notification.operator, join(",", notification.contact_emails)])
      ]) == toset([
      "Actual 20 GreaterThanOrEqualTo pat@example.com",
      "Forecasted 40 GreaterThanOrEqualTo pat@example.com",
      "Actual 100 GreaterThanOrEqualTo pat@example.com",
    ])
    error_message = "Emails must go to the supplied address at 1 spent, 2 forecast and 5 spent."
  }
}

run "outputs" {
  assert {
    condition = {
      operations_api_name = output.operations_api_name
      operations_api_url  = output.operations_api_url
      operations_web_name = output.operations_web_name
      operations_web_url  = output.operations_web_url
      } == {
      operations_api_name = "dmd-downs-ops-wus2-api-as"
      operations_api_url  = "https://api.example.com"
      operations_web_name = "dmd-downs-ops-wus2-web-ca"
      operations_web_url  = "https://dmd-downs-ops-wus2-web-ca.environment.example.com"
    }
    error_message = "The deploy workflow relies on these names and addresses."
  }
}
