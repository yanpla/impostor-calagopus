#!/usr/bin/env bash
# Links this repo's extension into a calagopus/panel checkout for development.
#
# The panel builds extensions from inside its own cargo/pnpm workspace, so the sources have to
# live at backend-extensions/<identifier>. This mirrors what `panel-rs extensions init` sets up,
# but points back at this repo so edits here are picked up without copying.
#
# Note that backend-extensions/<identifier> is created as a *real directory* whose children are
# symlinks, rather than as a symlink itself: the panel's `resync_extension_list` walks
# backend-extensions with DirEntry::file_type(), which does not follow symlinks, so a symlinked
# extension directory would be silently skipped.
set -euo pipefail

IDENTIFIER="dev_yanpla_impostor"
PACKAGE_NAME="dev.yanpla.impostor"

if [[ $# -lt 1 ]]; then
  echo "usage: $0 <path-to-calagopus-panel>" >&2
  exit 1
fi

PANEL="$(cd "$1" && pwd)"
REPO="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
EXTENSION="$REPO/extension"

if [[ ! -f "$PANEL/Cargo.toml" || ! -d "$PANEL/backend-extensions" ]]; then
  echo "error: $PANEL does not look like a calagopus panel checkout" >&2
  exit 1
fi

TARGET="$PANEL/backend-extensions/$IDENTIFIER"
rm -rf "$TARGET"
mkdir -p "$TARGET"
for entry in Cargo.toml Metadata.toml src frontend; do
  ln -s "$EXTENSION/$entry" "$TARGET/$entry"
done

# frontend/extensions/<id> -> backend-extensions/<id>/frontend (the panel's own convention)
rm -rf "$PANEL/frontend/extensions/$IDENTIFIER"
ln -s "../../backend-extensions/$IDENTIFIER/frontend" "$PANEL/frontend/extensions/$IDENTIFIER"

# Extensions import the panel's frontend deps (react, mantine, fontawesome, zod, ...) without
# declaring them, so module resolution has to be able to walk up into frontend/node_modules.
rm -rf "$PANEL/backend-extensions/node_modules"
ln -s "../frontend/node_modules" "$PANEL/backend-extensions/node_modules"

# ...and because this repo lives outside the panel tree, that upward walk never reaches the panel
# from here: bundlers resolve through the symlink to this repo's real path. Give the real path its
# own node_modules link so `@fortawesome/*`, `@mantine/*` and friends resolve during a vite build.
rm -rf "$EXTENSION/frontend/node_modules"
ln -s "$PANEL/frontend/node_modules" "$EXTENSION/frontend/node_modules"

# The panel generates this tsconfig for in-tree extensions using a relative path to frontend/src.
# That relative path does not reach the panel from an out-of-tree checkout, and vite resolves the
# `@/` alias through the tsconfig nearest the importing file - so write an absolute one here.
cat > "$EXTENSION/frontend/tsconfig.json" <<EOF
{
  "compilerOptions": {
    "jsx": "react-jsx",
    "moduleResolution": "bundler",
    "module": "esnext",
    "target": "esnext",
    "allowImportingTsExtensions": true,
    "noEmit": true,
    "paths": {
      "@/*": ["$PANEL/frontend/src/*"]
    },
    "types": ["$PANEL/frontend/src/vite-env.d.ts"]
  },
  "include": ["src"]
}
EOF

# Regenerate the list of compiled-in extensions. This is byte-for-byte what the panel's own
# `resync_extension_list` produces; keep it in sync if that generator changes.
DESCRIPTION="$(sed -n 's/^description = "\(.*\)"$/\1/p' "$EXTENSION/Cargo.toml" | head -1)"
VERSION="$(sed -n 's/^version = "\(.*\)"$/\1/p' "$EXTENSION/Cargo.toml" | head -1)"
NAME="$(sed -n 's/^name = "\(.*\)"$/\1/p' "$EXTENSION/Metadata.toml" | head -1)"
PANEL_VERSION="$(sed -n 's/^panel_version = "\(.*\)"$/\1/p' "$EXTENSION/Metadata.toml" | head -1)"

cat > "$PANEL/backend-extensions/internal-list/src/lib.rs" <<EOF
#![allow(clippy::default_constructed_unit_structs)]
#![allow(unused_imports)]

use shared::extensions::{ConstructedExtension, distr::MetadataToml};
use std::sync::Arc;

pub fn list() -> Vec<ConstructedExtension> {
    vec![
        ConstructedExtension {
            metadata_toml: MetadataToml {
                package_name: "$PACKAGE_NAME".to_string(),
                name: "$NAME".to_string(),
                panel_version: semver::VersionReq::parse("$PANEL_VERSION").unwrap(),
                license_text: None,
            },
            package_name: "$PACKAGE_NAME",
            description: "$DESCRIPTION",
            authors: &["yanpla"],
            version: semver::Version::parse("$VERSION").unwrap(),
            extension: Arc::new(${IDENTIFIER}::ExtensionStruct::default()),
        },
    ]
}
EOF

cat "$PANEL/backend-extensions/internal-list/Cargo.template.toml" > "$PANEL/backend-extensions/internal-list/Cargo.toml"
echo "$IDENTIFIER = { path = \"../$IDENTIFIER\" }" >> "$PANEL/backend-extensions/internal-list/Cargo.toml"

echo "linked $IDENTIFIER into $PANEL"
