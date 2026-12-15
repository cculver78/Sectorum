import { sectorumApi } from './src/api/client';
import { loadReactSession } from './src/storage';

async function test() {
  const session = loadReactSession();
  const galaxies = await sectorumApi.getGalaxies(session);
  const activeGalaxy = galaxies[0]?.galaxyID;
  if (!activeGalaxy) return;

  const result = await sectorumApi.command('getplayerknownobjectives', [activeGalaxy], session);
  console.log("RAW RESULT:", result);
  try {
    const parsed = JSON.parse(result);
    console.log("PARSED TYPE:", typeof parsed);
    console.log("IS ARRAY?", Array.isArray(parsed));
    console.log("PARSED VALUE:", parsed);
  } catch {
    console.log("FAILED TO PARSE JSON");
  }
}
test();
