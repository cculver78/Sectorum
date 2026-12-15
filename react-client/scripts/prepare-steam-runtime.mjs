import { copyFileSync, existsSync, mkdirSync, readFileSync } from 'node:fs';
import { log } from 'node:console';
import { dirname, join, resolve } from 'node:path';
import process from 'node:process';
import { fileURLToPath } from 'node:url';

const projectRoot = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const tauriRoot = join(projectRoot, 'src-tauri');
const buildKind = process.argv[2] === '--dev' ? 'debug' : 'release';

if (process.platform !== 'win32' || process.arch !== 'x64') {
  throw new Error('Steam-enabled Tauri builds are currently supported on Windows x64 only.');
}

const rawAppId = process.env.SECTORUM_STEAM_APP_ID;
if (!rawAppId || !/^\d+$/.test(rawAppId) || BigInt(rawAppId) < 1n || BigInt(rawAppId) > 4294967295n) {
  throw new Error('Set SECTORUM_STEAM_APP_ID to a positive decimal Steam App ID before building.');
}

const redistributableDir = process.env.STEAMWORKS_REDIST_DIR;
if (!redistributableDir) {
  throw new Error('Set STEAMWORKS_REDIST_DIR to the Steamworks SDK x64 redistributable directory.');
}

const candidates = [
  join(redistributableDir, 'steam_api64.dll'),
  join(redistributableDir, 'win64', 'steam_api64.dll'),
];
const sourceDll = candidates.find(existsSync);
if (!sourceDll) {
  throw new Error(`steam_api64.dll was not found under STEAMWORKS_REDIST_DIR (${redistributableDir}).`);
}

const dllBytes = readFileSync(sourceDll);
const peOffset = dllBytes.length >= 0x40 ? dllBytes.readUInt32LE(0x3c) : -1;
if (peOffset < 0 || peOffset + 6 > dllBytes.length || dllBytes.toString('ascii', peOffset, peOffset + 4) !== 'PE\0\0' || dllBytes.readUInt16LE(peOffset + 4) !== 0x8664) {
  throw new Error('The selected steam_api64.dll is not a valid Windows x64 PE image.');
}

const localRuntime = join(tauriRoot, 'steam', 'steam_api64.dll');
const targetRuntime = join(tauriRoot, 'target', buildKind, 'steam_api64.dll');
mkdirSync(dirname(localRuntime), { recursive: true });
mkdirSync(dirname(targetRuntime), { recursive: true });
copyFileSync(sourceDll, localRuntime);
copyFileSync(sourceDll, targetRuntime);

log(`Prepared Steam x64 runtime for ${buildKind} build (App ID ${rawAppId}).`);
