import { sectorumApi } from './src/api/client';
import { loadReactSession } from './src/storage';

async function test() {
  const session = loadReactSession();
  const galaxies = await sectorumApi.getGalaxies(session);
  const activeGalaxy = galaxies[0]?.galaxyID;
  if (!activeGalaxy) return;

  const result = await sectorumApi.command('getshortestpath', [activeGalaxy, 1, 43, 0], session);
  console.log("RAW PATH:", result);
}
test();
