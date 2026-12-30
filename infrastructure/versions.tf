terraform {
  required_version = "1.17.3"

  required_providers {
    azapi = {
      source  = "Azure/azapi"
      version = "2.14.0"
    }
    azurerm = {
      source  = "hashicorp/azurerm"
      version = "5.16.0"
    }
  }

  # The storage account and container names are passed to terraform init
  backend "azurerm" {
    key              = "downs.tfstate"
    use_azuread_auth = true
  }
}

# The subscription comes from ARM_SUBSCRIPTION_ID, because this repo is public
provider "azurerm" {
  resource_provider_registrations = "none"
  storage_use_azuread             = true

  features {
    key_vault {
      # The deploy identity may not purge vaults. A deleted vault stays recoverable for 7 days
      purge_soft_delete_on_destroy = false
    }
  }
}

provider "azapi" {
  skip_provider_registration = true
}
