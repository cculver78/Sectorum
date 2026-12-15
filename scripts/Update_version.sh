#!/bin/bash

# Sectorum Version Update Script
# Updates version in: pubspec.yaml, constants.dart, protocol.ts (React), sectorum.config
# Then copies sectorum.config to C:\SectorumData (via /mnt/c if on WSL)

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PUBSPEC="$SCRIPT_DIR/sectorum/pubspec.yaml"
CONSTANTS="$SCRIPT_DIR/sectorum/lib/constants.dart"
REACT_PROTOCOL="$SCRIPT_DIR/react-client/src/api/protocol.ts"
SWARM_PROTOCOL="$SCRIPT_DIR/swarm-client/src/api/protocol.ts"
SWARM_USER_MANUAL="$SCRIPT_DIR/General/SWARM_USER_MANUAL.md"
SWARM_DEV_DOC="$SCRIPT_DIR/General/DEV_DOC_SWARM.md"
CONFIG="$SCRIPT_DIR/General/sectorum.config"
DEST_DIR="c:/SectorumData"

# Get current version from pubspec.yaml
CURRENT_VERSION=$(grep -oP 'version:\s*\K[0-9]+\.[0-9]+\.[0-9]+(\.[0-9]+)?' "$PUBSPEC")

echo "Current version: $CURRENT_VERSION"
read -p "Enter new version number: " NEW_VERSION

# Validate version format
if [[ ! $NEW_VERSION =~ ^[0-9]+\.[0-9]+\.[0-9]+(\.[0-9]+)?$ ]]; then
    echo "Error: Invalid version format. Use X.Y.Z or X.Y.Z.W (e.g., 1.1.30 or 1.2.5.1)"
    exit 1
fi

echo ""
echo "Updating version from $CURRENT_VERSION to $NEW_VERSION..."

# Update pubspec.yaml
sed -i "s/version: $CURRENT_VERSION/version: $NEW_VERSION/" "$PUBSPEC"
echo "  ✓ Updated pubspec.yaml"

# Update constants.dart
sed -i "s/APP_VERSION = '$CURRENT_VERSION'/APP_VERSION = '$NEW_VERSION'/" "$CONSTANTS"
echo "  ✓ Updated constants.dart"

# Update React client protocol.ts
REACT_CURRENT=$(grep -oP "APP_VERSION = '\K[0-9]+\.[0-9]+\.[0-9]+(\.[0-9]+)?" "$REACT_PROTOCOL")
sed -i "s/APP_VERSION = '$REACT_CURRENT'/APP_VERSION = '$NEW_VERSION'/" "$REACT_PROTOCOL"
echo "  ✓ Updated protocol.ts (React client: $REACT_CURRENT → $NEW_VERSION)"

# Update SWARM client protocol.ts
if [ -f "$SWARM_PROTOCOL" ]; then
    SWARM_CURRENT=$(grep -oP "APP_VERSION = '\K[0-9]+\.[0-9]+\.[0-9]+(\.[0-9]+)?" "$SWARM_PROTOCOL")
    sed -i "s/APP_VERSION = '$SWARM_CURRENT'/APP_VERSION = '$NEW_VERSION'/" "$SWARM_PROTOCOL"
    echo "  ✓ Updated protocol.ts (SWARM client: $SWARM_CURRENT → $NEW_VERSION)"
fi

# Update SWARM User Manual
if [ -f "$SWARM_USER_MANUAL" ]; then
    sed -i "s/\*\*Version:\*\* [0-9]\+\.[0-9]\+\.[0-9]\+\(\.[0-9]\+\)\?/**Version:** $NEW_VERSION/" "$SWARM_USER_MANUAL"
    echo "  ✓ Updated SWARM_USER_MANUAL.md"
fi

# Update SWARM Developer Architecture Doc
if [ -f "$SWARM_DEV_DOC" ]; then
    sed -i "s/TW v[0-9]\+\.[0-9]\+\.[0-9]\+\(\.[0-9]\+\)\? P(SWARM)/TW v$NEW_VERSION P(SWARM)/" "$SWARM_DEV_DOC"
    echo "  ✓ Updated DEV_DOC_SWARM.md"
fi

# Update sectorum.config
sed -i "s/ServerVersion\" value=\"$CURRENT_VERSION\"/ServerVersion\" value=\"$NEW_VERSION\"/" "$CONFIG"
echo "  ✓ Updated sectorum.config"

# Copy config to C:\SectorumData (via WSL mount point)
if [ -d "$DEST_DIR" ]; then
    cp "$CONFIG" "$DEST_DIR/"
    echo "  ✓ Copied sectorum.config to $DEST_DIR"
else
    echo "  ⚠ Warning: $DEST_DIR not found. Skipping copy."
    echo "    (If not on WSL, manually copy sectorum.config to C:\\SectorumData)"
fi

echo ""
echo "Done! Version updated to $NEW_VERSION"
