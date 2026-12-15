const FUN_SPECIALS = '._%*!@^#|';

function getFunEncryptKey(seed: string): number {
  let key = 0;
  for (let index = 0; index < seed.length; index += 1) {
    key += index % 2 === 0 ? 1 : index;
  }
  return key;
}

/** Compatible port of Flutter's FunEncryption.doFunEncrypt. */
export function funEncrypt(data: string, seed: string, specialsOverride = ''): string {
  const specials = specialsOverride || '%';
  const key = getFunEncryptKey(seed);
  let result = [...String(key)].reverse().join('') + specials[Math.floor(Math.random() * specials.length)];

  for (let index = 0; index < data.length; index += 1) {
    const code = String(data.charCodeAt(index) + key);
    if (index % 2 === 0) {
      const second = Math.floor(Math.random() * 5) + 5;
      result += `${second - code.length}${second}${code}`;
    } else {
      const first = Math.floor(Math.random() * 5) + 5;
      result += `${first}${first - code.length}${code}`;
    }
    if (Math.floor(Math.random() * 100) < 40) {
      result += specials[Math.floor(Math.random() * specials.length)];
    }
  }

  return result;
}

/** Compatible port of Flutter's FunEncryption.doFunDecrypt. */
export function funDecrypt(data: string): string {
  try {
    let lowestKeyIndex = Number.POSITIVE_INFINITY;
    for (const special of FUN_SPECIALS) {
      const index = data.indexOf(special);
      if (index !== -1 && index < lowestKeyIndex) {
        lowestKeyIndex = index;
      }
    }

    if (!Number.isFinite(lowestKeyIndex)) {
      return data;
    }

    const reversedKey = data.substring(0, lowestKeyIndex);
    const key = Number([...reversedKey].reverse().join(''));
    let encoded = data.substring(lowestKeyIndex + 1);
    for (const special of FUN_SPECIALS) {
      encoded = encoded.replaceAll(special, '');
    }

    let result = '';
    let position = 0;
    let secondIsLarger = true;

    while (position < encoded.length) {
      const first = Number(encoded[position]);
      const second = Number(encoded[position + 1]);
      const length = secondIsLarger ? second - first : first - second;
      const rawCode = Number(encoded.substring(position + 2, position + 2 + length));
      result += String.fromCharCode(rawCode - key);
      position += 2 + length;
      secondIsLarger = !secondIsLarger;
    }

    return result;
  } catch {
    return data;
  }
}

export async function sha1Hex(value: string): Promise<string> {
  const bytes = new TextEncoder().encode(value);
  const digest = await globalThis.crypto.subtle.digest('SHA-1', bytes);
  return Array.from(new Uint8Array(digest))
    .map((byte) => byte.toString(16).padStart(2, '0'))
    .join('');
}

export async function hashPassword(password: string, decryptedSeed: string): Promise<string> {
  return sha1Hex(password + decryptedSeed);
}

export { getFunEncryptKey };
