// After exporting the 200 frames with Aseprite as title000.png ... title199.png:
// node ExportVigilia.cjs <frames directory> <output directory>
// Requires Node.js and ffmpeg on PATH. The tile layout is shared with Vigilia.shader.
const { spawn, spawnSync } = require('node:child_process');
const { createHash } = require('node:crypto');
const path = require('node:path');
const fs = require('node:fs');

const [, , source, output] = process.argv;
if (!source || !output) throw Error('Expected input and output directories');
const tile = 12, columns = 341;
const width = 1536, height = 864, count = 200;
const mapWidth = 1280, mapHeight = 1440;
const frame = Buffer.alloc(width * height * 4);
const map = Buffer.alloc(mapWidth * mapHeight * 3);
const block = Buffer.alloc(tile * tile * 4);
const indices = new Map();
const tiles = [];
let offset = 0, index = 0;

function packFrame() {
    const originX = (index % 10) * (width / tile);
    const originY = Math.floor(index / 10) * (height / tile);
    for (let y = 0; y < height; y += tile) {
        for (let x = 0; x < width; x += tile) {
            for (let row = 0; row < tile; row++) {
                const src = ((row + y) * width + x) * 4;
                frame.copy(block, row * tile * 4, src, src + tile * 4);
            }
            const key = createHash('sha256').update(block).digest('base64');
            let id = indices.get(key);
            if (id === undefined) {
                id = tiles.push(Buffer.from(block)) - 1;
                indices.set(key, id);
            }
            if (!tiles[id].equals(block)) throw Error('Tile mismatch');
            const pos = (originY + y / tile) * mapWidth + originX + x / tile;
            map.writeUIntLE(id, pos * 3, 3);
        }
    }
    index++;
}

function encode(file, pixels, format, w, h) {
    const result = spawnSync('ffmpeg', ['-v', 'error', '-y', '-f', 'rawvideo',
        '-pix_fmt', format, '-s', w + 'x' + h, '-i', 'pipe:0', '-frames:v', '1',
        path.join(output, file)], { windowsHide: true, input: pixels });
    if (result.error || result.status !== 0) throw result.error || Error(result.stderr.toString());
}

const reader = spawn('ffmpeg', ['-v', 'error', '-i', path.join(source, 'title%03d.png'),
    '-pix_fmt', 'rgba', '-f', 'rawvideo', 'pipe:1'], { windowsHide: true, stdio: ['ignore', 'pipe', 'inherit'] });
reader.stdout.on('data', chunk => {
    let cursor = 0;
    while (cursor < chunk.length) {
        const size = Math.min(frame.length - offset, chunk.length - cursor);
        chunk.copy(frame, offset, cursor, cursor + size);
        cursor += size;
        offset += size;
        if (offset === frame.length) {
            packFrame();
            offset = 0;
        }
    }
});
reader.on('close', code => {
    if (code || offset || index !== count) throw Error('Expected 200 frames at 1536x864');
    const w = columns * tile, h = Math.ceil(tiles.length / columns) * tile;
    if (h > 4096) throw Error('Atlas exceeds the texture import limit');
    const atlas = Buffer.alloc(w * h * 4);
    tiles.forEach((block, id) => {
        const x = id % columns * tile, y = Math.floor(id / columns) * tile;
        for (let row = 0; row < tile; row++) {
            block.copy(atlas, ((y + row) * w + x) * 4, row * tile * 4, (row + 1) * tile * 4);
        }
    });
    fs.mkdirSync(output, { recursive: true });
    encode('Vigilia.png', atlas, 'rgba', w, h);
    encode('Frames.png', map, 'rgb24', mapWidth, mapHeight);
    console.log(index, 'frames,', tiles.length, 'unique tiles');
});
