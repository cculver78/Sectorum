import { copyFileSync, existsSync, mkdirSync, readdirSync, rmSync } from 'node:fs';
import { log } from 'node:console';
import { dirname, join, resolve } from 'node:path';
import { fileURLToPath } from 'node:url';
import process from 'node:process';

const projectRoot = resolve(dirname(fileURLToPath(import.meta.url)), '..');
const releaseDir = join(projectRoot, 'src-tauri', 'target', 'release');
const stagingDir = join(projectRoot, 'steam-stage', 'windows-x64');
const executableCandidates = ['Sectorum.exe', 'sectorum-desktop.exe'];
const executable = executableCandidates.map((name) => join(releaseDir, name)).find(existsSync);
const redistributable = join(releaseDir, 'steam_api64.dll');

if (process.platform !== 'win32' || process.arch !== 'x64') {
  throw new Error('Steam depot staging is currently supported on Windows x64 only.');
}
if (!executable || !existsSync(redistributable)) {
  throw new Error('The Steam release executable or steam_api64.dll is missing from src-tauri/target/release.');
}

rmSync(stagingDir, { recursive: true, force: true });
mkdirSync(stagingDir, { recursive: true });
copyFileSync(executable, join(stagingDir, 'Sectorum.exe'));
copyFileSync(redistributable, join(stagingDir, 'steam_api64.dll'));

const stagedFiles = readdirSync(stagingDir).sort();
if (stagedFiles.join(',') !== 'Sectorum.exe,steam_api64.dll' || stagedFiles.includes('steam_appid.txt')) {
  throw new Error('Steam staging contains an unexpected file.');
}

log(`Steam Windows x64 depot files staged in ${stagingDir}.`);
