#!/usr/bin/env bash
# What run.sh needs on a GitHub machine: hardware acceleration for the emulator and the functional suite with ci/app-test in it.
set -euo pipefail
cd "$(dirname "$0")/../.."                       # App/Kmila
echo 'KERNEL=="kvm", GROUP="kvm", MODE="0666", OPTIONS+="static_node=kvm"' | sudo tee /etc/udev/rules.d/99-kvm4all.rules > /dev/null
sudo udevadm control --reload-rules; sudo udevadm trigger --name-match=kvm
git clone -q --depth 1 https://github.com/Kmila9s/Tests.git Tests
cp -R ci/app-test Tests/Playwright/; mv Tests/Playwright/app-test/playwright.app.config.ts Tests/Playwright/
cd Tests/Playwright; npm ci --no-audit --no-fund
