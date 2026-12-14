#!/usr/bin/env node
// Fails when a package.json override is no longer needed, so overrides cannot outlive the upstream fix.
const fs = require('node:fs');
const path = require('node:path');
const semver = require('semver');

const root = path.resolve(process.argv[2] ?? path.join(__dirname, '..'));
const manifest = JSON.parse(fs.readFileSync(path.join(root, 'package.json'), 'utf8'));
const lock = JSON.parse(fs.readFileSync(path.join(root, 'package-lock.json'), 'utf8'));
const overrides = Object.entries(manifest.overrides ?? {});
const errors = [];

for (const [name, wanted] of overrides) {
  if (typeof wanted !== 'string') {
    errors.push(name + ': nested overrides are not supported by this check; use a plain version range.');
    continue;
  }
  const floor = semver.minVersion(wanted);
  const dependents = [];
  for (const [where, pkg] of Object.entries(lock.packages ?? {})) {
    if (where === '') continue;
    const range = pkg.dependencies?.[name] ?? pkg.optionalDependencies?.[name] ?? pkg.peerDependencies?.[name];
    if (range) dependents.push({ where, range });
  }
  if (dependents.length === 0) {
    errors.push(name + ': nothing in package-lock.json depends on it anymore. Delete the override.');
    continue;
  }
  const blocking = dependents.filter((d) => !semver.satisfies(floor, d.range, { includePrerelease: true }));
  if (blocking.length === 0) {
    errors.push(
      name + ' ' + wanted + ': every dependent already accepts ' + floor.version + ' (' +
        dependents.map((d) => d.where.replace(/^.*node_modules\//, '') + ' ' + d.range).join(', ') +
        '). Delete the override and run npm install; the lockfile keeps the fixed version.',
    );
  } else {
    console.log(name + ' ' + wanted + ' still needed: ' +
      blocking.map((d) => d.where.replace(/^.*node_modules\//, '') + ' wants ' + d.range).join(', '));
  }
}

if (errors.length > 0) {
  console.error('Redundant npm overrides in package.json:\n' + errors.map((e) => '  ' + e).join('\n'));
  process.exit(1);
}
console.log(overrides.length + ' npm override(s) checked; all still needed.');
