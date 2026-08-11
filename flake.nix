{
  description = "Impostor admin panel as a Calagopus extension (Rust backend + React frontend + C# Impostor plugin)";

  inputs = {
    nixpkgs.url = "github:nixos/nixpkgs/nixos-unstable";
    fenix = {
      url = "github:nix-community/fenix";
      inputs.nixpkgs.follows = "nixpkgs";
    };
  };

  outputs = {
    self,
    nixpkgs,
    fenix,
  }: let
    supportedSystems = ["x86_64-linux" "aarch64-linux" "x86_64-darwin" "aarch64-darwin"];
    forAllSystems = f:
      nixpkgs.lib.genAttrs supportedSystems (system:
        f {
          inherit system;
          pkgs = import nixpkgs {inherit system;};
        });
  in {
    devShells = forAllSystems ({
      pkgs,
      system,
      ...
    }: let
      # Matches the toolchain calagopus/panel builds with (rust-version 1.97.0).
      rustToolchain = with fenix.packages.${system};
        combine (with stable; [cargo rustc clippy rustfmt rust-src rust-analyzer]);
    in {
      default = pkgs.mkShell {
        packages = [
          rustToolchain

          # Panel backend build deps
          pkgs.pkg-config
          pkgs.openssl
          pkgs.postgresql # libpq for sqlx

          # Panel frontend
          pkgs.nodejs_24
          pkgs.pnpm

          # Impostor plugin
          pkgs.dotnet-sdk_8

          pkgs.git
          pkgs.jq
          pkgs.unzip
        ];

        env = {
          # sqlx compiles offline against the panel's checked-in .sqlx cache.
          SQLX_OFFLINE = "true";
          # Keep NuGet/dotnet state inside the repo instead of $HOME.
          DOTNET_CLI_TELEMETRY_OPTOUT = "1";
          DOTNET_NOLOGO = "1";
          DOTNET_ROOT = "${pkgs.dotnet-sdk_8}";
          PKG_CONFIG_PATH = "${pkgs.openssl.dev}/lib/pkgconfig";
        };

        shellHook = ''
          echo "impostor-calagopus dev shell"
          echo "  rust    $(cargo --version 2>/dev/null)"
          echo "  node    $(node --version 2>/dev/null)"
          echo "  pnpm    $(pnpm --version 2>/dev/null)"
          echo "  dotnet  $(dotnet --version 2>/dev/null)"
          echo
          echo "  ./scripts/link-panel.sh <path-to-calagopus-panel>   link extension into a panel checkout"
        '';
      };
    });
  };
}
