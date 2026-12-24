{
  description = "mplus-keybot development shell";

  inputs = {
    nixpkgs.url = "github:NixOS/nixpkgs/nixos-unstable";
    flake-utils.url = "github:numtide/flake-utils";
    nix-dotnet.url = "github:adampoit/nix-dotnet";
  };

  outputs = {
    flake-utils,
    nix-dotnet,
    nixpkgs,
    ...
  }:
    flake-utils.lib.eachDefaultSystem (system: let
      pkgs = import nixpkgs {inherit system;};
      dotnetSdk = nix-dotnet.lib.${system}.mkDotnet {
        globalJsonPath = ./global.json;
        outputHashes = {
          aarch64-darwin = "sha256-jB/PywK7r70jJqXIzZ147UDSyea8xYiV9+G5uTxH56Q=";
          x86_64-linux = "sha256-RwFJaHwjwecD6MoRVJtCArYYcsVgF/MvlSaaMIjNHKk=";
        };
      };
    in {
      devShells.default = pkgs.mkShell {
        packages = [dotnetSdk pkgs.nodejs_24 pkgs.alejandra pkgs.openssl];
        env = {
          DOTNET_CLI_TELEMETRY_OPTOUT = "1";
          DOTNET_NOLOGO = "1";
          PLAYWRIGHT_NODEJS_PATH = "${pkgs.nodejs_24}/bin/node";
        };
      };
      formatter = pkgs.alejandra;
    });
}
