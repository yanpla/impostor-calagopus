/**
 * Emits the extension's English translations to
 * `extension/frontend/public/translations/en/dev.yanpla.impostor.json`.
 *
 * The panel ships a `pnpm build:translations` that is supposed to do this, but it discovers
 * extensions with `fs.glob('extensions/*&#47;src/translations.ts')`, and Node's glob does not
 * traverse symlinked directories - which is exactly what `frontend/extensions/<id>` always is.
 * Shipping the generated JSON inside the extension sidesteps that entirely: the panel's vite
 * translations plugin discovers `extensions/*&#47;public/translations` with `existsSync`, which
 * does follow symlinks.
 *
 * Run via `scripts/build-translations.sh` (which supplies tsx from a panel checkout).
 */
import fs from 'node:fs/promises';
import path from 'node:path';

const PACKAGE_NAME = 'dev.yanpla.impostor';

const here = path.dirname(new URL(import.meta.url).pathname);
const frontend = path.resolve(here, '..', 'extension', 'frontend');

const { default: translations } = await import(path.join(frontend, 'src', 'translations.ts'));

const outDir = path.join(frontend, 'public', 'translations', 'en');
await fs.mkdir(outDir, { recursive: true });

const payload = {
  items: translations.itemsObj,
  translations: translations.obj,
};

const outFile = path.join(outDir, `${PACKAGE_NAME}.json`);
await fs.writeFile(outFile, `${JSON.stringify(payload, null, 2)}\n`);

console.log(`wrote ${path.relative(path.resolve(here, '..'), outFile)}`);
