# lintumi for macOS. Needs Xcode, xcodegen and swiftlint (Homebrew).
PROJECT      := Lintumi.xcodeproj
SCHEME       := Lintumi
DERIVED_DATA := build/DerivedData
PRODUCTS     := $(DERIVED_DATA)/Build/Products
KIT          := Packages/LintumiKit
# One version for all the apps. Another one is refused by the scripts.
VERSION      ?= $(strip $(shell cat ../../VERSION))

# Team for signing: $TEAM_ID, else the gitignored .team-id. Never echoed. Without one the build is signed ad hoc,
# and without the hardened runtime, which would refuse to load Sparkle.
TEAM_ID ?= $(strip $(shell cat .team-id 2>/dev/null))
ifeq ($(TEAM_ID),)
SIGNING := CODE_SIGN_STYLE=Manual CODE_SIGN_IDENTITY=- DEVELOPMENT_TEAM= ENABLE_HARDENED_RUNTIME=NO
MASK    := cat
else
SIGNING := CODE_SIGN_STYLE=Manual CODE_SIGN_IDENTITY="Apple Development" PROVISIONING_PROFILE_SPECIFIER= DEVELOPMENT_TEAM="$(TEAM_ID)"
MASK    := sed "s/$(TEAM_ID)/<team>/g"
endif

XCODEBUILD = set -o pipefail; xcodebuild -project $(PROJECT) -scheme $(SCHEME) -destination 'platform=macOS,arch=arm64' \
	-derivedDataPath $(DERIVED_DATA) MARKETING_VERSION=$(VERSION) $(SIGNING)

SHELL := /bin/bash
.PHONY: gen build build-release run demo test test-live lint release publish sparkle-key clean

gen:
	xcodegen generate --spec project.yml

build: gen
	@echo "xcodebuild Debug"
	@$(XCODEBUILD) -configuration Debug build 2>&1 | $(MASK)

# Optimized, for this Mac only: not notarized. `make release` makes the one for others.
build-release: gen
	@echo "xcodebuild Release"
	@$(XCODEBUILD) -configuration Release CURRENT_PROJECT_VERSION=2 build 2>&1 | $(MASK)

run: build
	-@pkill -x lintumi 2>/dev/null; true
	open "$(PRODUCTS)/Debug/lintumi.app"

# Invented data: no server, no phone. Options in Lintumi/Debug/Demo.swift, as in: make demo ARGS="--window settings --theme dark"
demo: build
	open -n "$(PRODUCTS)/Debug/lintumi.app" --args --demo $(or $(ARGS),--window main)

test:
	cd "$(KIT)" && swift test

# The whole way against the API of `pnpm dev`, with a pretend phone and made-up data.
test-live:
	cd "$(KIT)" && LINTUMI_TEST_API=http://localhost:3100 swift test --filter LiveTests

lint:
	swiftlint lint --strict
	scripts/check-strings.py

# Developer ID signed, notarized DMG and zip in build/release/dist. Nothing is uploaded. SKIP_NOTARIZE=1 for a local test.
release:
	@TEAM_ID="$(TEAM_ID)" scripts/release.sh "$(VERSION)" $(if $(BUILD),--build "$(BUILD)") $(if $(filter 1,$(SKIP_NOTARIZE)),--skip-notarize)

# Puts what `make release` made on lintumi.com/releases, the update feed last. DRY_RUN=1 stops before the upload.
# scripts/release.sh at the root calls it, together with the other apps.
publish:
	@VERSION="$(VERSION)" YES="$(YES)" DRY_RUN="$(DRY_RUN)" scripts/publish.sh

# Sparkle's key in the login keychain (account "lintumi"): made on first use. Prints the public half, for project.yml.
sparkle-key:
	@"$$(scripts/sparkle-tools.sh)/generate_keys" --account lintumi >/dev/null 2>&1 || true
	@"$$(scripts/sparkle-tools.sh)/generate_keys" --account lintumi -p

clean:
	safe-rm build $(PROJECT) $(KIT)/.build
