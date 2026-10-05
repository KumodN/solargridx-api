resource "azurerm_virtual_network" "solargridx" {
  name                = "solargridx-vnet"
  location            = data.azurerm_resource_group.solargridx.location
  resource_group_name = data.azurerm_resource_group.solargridx.name
  address_space       = ["10.0.0.0/16"]
}