locals {
  location = "westus2"

  operations_web_name = "dmd-downs-ops-wus2-web-ca"
  # Built from its parts, because the API needs this address before the Operations web exists
  operations_web_url = "https://${local.operations_web_name}.${azurerm_container_app_environment.downs.default_domain}"
  operations_api_url = "https://${azurerm_linux_web_app.operations_api.default_hostname}"
}

data "azurerm_subscription" "current" {}

# Looked up so that a wrong name fails before anything is created
data "azurerm_resource_group" "downs" {
  name = var.resource_group_name
}

resource "azurerm_service_plan" "downs" {
  name                = "dmd-downs-wus2-asp"
  resource_group_name = data.azurerm_resource_group.downs.name
  location            = local.location
  os_type             = "Linux"
  sku_name            = "F1"
}

resource "azurerm_linux_web_app" "operations_api" {
  name                = "dmd-downs-ops-wus2-api-as"
  resource_group_name = data.azurerm_resource_group.downs.name
  location            = local.location
  service_plan_id     = azurerm_service_plan.downs.id
  https_only          = true

  ftp_publish_basic_authentication_enabled       = false
  webdeploy_publish_basic_authentication_enabled = false

  identity {
    type         = "UserAssigned"
    identity_ids = [azurerm_user_assigned_identity.operations_api.id]
  }

  site_config {
    # The Free tier doesn't allow Always On
    always_on  = false
    ftps_state = "Disabled"

    application_stack {
      dotnet_version = "10.0"
    }
  }

  app_settings = {
    # Tells the API who is calling and that they used HTTPS, because Azure's proxy is in between
    ASPNETCORE_FORWARDEDHEADERS_ENABLED = "true"
    ConnectionStrings__Downs = join(";", [
      "Server=tcp:${azurerm_mssql_server.downs.fully_qualified_domain_name},1433",
      "Database=${azapi_resource.database.name}",
      "Authentication=Active Directory Managed Identity",
      "User ID=${azurerm_user_assigned_identity.operations_api.client_id}",
      "Encrypt=True",
    ])
    # The sign-in keys and the accounts key are only in the vault. The setup guide creates them
    KeyVault__Address          = azurerm_key_vault.downs.vault_uri
    KeyVault__IdentityClientId = azurerm_user_assigned_identity.operations_api.client_id
    PortalOrigin               = local.operations_web_url
    WEBSITE_RUN_FROM_PACKAGE   = "1"
  }

  lifecycle {
    # The deploy workflow records the live version here
    ignore_changes = [tags["commit"]]
  }
}

# No log destination, because storing logs costs money. Logs can still be watched live
resource "azurerm_container_app_environment" "downs" {
  name                = "dmd-downs-wus2-cae"
  resource_group_name = data.azurerm_resource_group.downs.name
  location            = local.location

  # Azure adds this profile to every environment. Without it here, each plan would remove it
  workload_profile {
    name                  = "Consumption"
    workload_profile_type = "Consumption"
  }
}

resource "azurerm_container_app" "operations_web" {
  name                         = local.operations_web_name
  resource_group_name          = data.azurerm_resource_group.downs.name
  container_app_environment_id = azurerm_container_app_environment.downs.id
  workload_profile_name        = "Consumption"
  revision_mode                = "Single"

  template {
    min_replicas = 0
    max_replicas = 1

    container {
      name = "operations-web"
      # Only used when the app is first created. The deploy workflow then sets the live version
      image  = "ghcr.io/davidderf/downs-operations-web:setup"
      cpu    = 0.25
      memory = "0.5Gi"

      env {
        name  = "API_BASE_URL"
        value = local.operations_api_url
      }
    }
  }

  ingress {
    external_enabled           = true
    target_port                = 8080
    allow_insecure_connections = false

    traffic_weight {
      latest_revision = true
      percentage      = 100
    }
  }

  lifecycle {
    ignore_changes = [template[0].container[0].image]
  }
}

resource "azurerm_consumption_budget_subscription" "downs" {
  name            = "dmd-downs-budget"
  subscription_id = data.azurerm_subscription.current.id
  amount          = 5
  time_grain      = "Monthly"

  time_period {
    # Azure refuses a start date in a past month
    start_date = formatdate("YYYY-MM-01'T'00:00:00'Z'", plantimestamp())
  }

  # The thresholds are percentages of the amount. The first two warn before the $2 a month limit
  notification {
    threshold_type = "Actual"
    threshold      = 20
    operator       = "GreaterThanOrEqualTo"
    contact_emails = [var.budget_alert_email]
  }

  notification {
    threshold_type = "Forecasted"
    threshold      = 40
    operator       = "GreaterThanOrEqualTo"
    contact_emails = [var.budget_alert_email]
  }

  notification {
    threshold_type = "Actual"
    threshold      = 100
    operator       = "GreaterThanOrEqualTo"
    contact_emails = [var.budget_alert_email]
  }

  lifecycle {
    # Changing the start date would replace the budget every month
    ignore_changes = [time_period]
  }
}
