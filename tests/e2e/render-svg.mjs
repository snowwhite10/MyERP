import { chromium } from 'playwright';
import { readFile } from 'node:fs/promises';

// DocGen use case diagrams (ADR-292): one self-contained SVG file to one PNG file.
const [input, output] = process.argv.slice(2);
if (!input || !output) throw new Error('Usage: node render-svg.mjs INPUT.svg OUTPUT.png');
const svg = await readFile(input, 'utf8');

const browser = await chromium.launch({ headless: true });
try {
  const page = await browser.newPage({ viewport: { width: 1000, height: 1000 }, deviceScaleFactor: 2, colorScheme: 'light' });
  await page.setContent(`<!doctype html><meta charset="utf-8"><style>body{margin:0}svg{display:block}</style>${svg}`);
  await page.locator('svg').screenshot({ path: output, animations: 'disabled' });
} finally {
  await browser.close();
}
