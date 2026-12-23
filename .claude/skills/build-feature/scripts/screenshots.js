// 플레이 모드 화면을 찍어 Logs/Screenshots에 모으고, 사용자에게 보여 줄 페이지를 만든다
//   node screenshots.js capture <기능> <장면> "<설명>"   화면 한 장 저장
//   node screenshots.js page <기능> "<제목>"             모은 화면을 Orca 채팅용 페이지로 만듦
// <기능>과 <장면>은 파일 이름이 되므로 영문 소문자, 숫자, -만 쓴다
const fs = require('fs');
const path = require('path');
const { execFileSync } = require('child_process');

const [mode, feature, ...rest] = process.argv.slice(2);
const isSlug = text => /^[a-z0-9-]+$/.test(text ?? '');
const fail = message => { console.error(message); process.exit(1); };

if (!['capture', 'page'].includes(mode) || !isSlug(feature)) {
    fail('사용법: capture <기능> <장면> "<설명>" | page <기능> "<제목>" (이름은 영문 소문자, 숫자, -)');
}

const root = execFileSync('git', ['rev-parse', '--show-toplevel'], { cwd: __dirname, encoding: 'utf8' }).trim();
const relativeFolder = `Logs/Screenshots/${feature}`;
const folder = path.join(root, relativeFolder);
const listPath = path.join(folder, 'list.json');
const readList = () => (fs.existsSync(listPath) ? JSON.parse(fs.readFileSync(listPath, 'utf8')) : []);
const unity = (...args) => execFileSync('unity', ['command', ...args], { cwd: root, encoding: 'utf8' });

if (mode === 'capture') {
    const [scene, caption] = rest;
    if (!isSlug(scene) || !caption) {
        fail('장면 이름(영문 소문자, 숫자, -)과 설명이 필요합니다.');
    }

    // 플레이 중이 아니면 게임 화면이 비어 있음
    if (JSON.parse(unity('editor', 'status', '--json')).playMode === 'stopped') {
        fail('플레이 모드가 꺼져 있어 찍지 않았습니다.');
    }

    // 같은 장면을 다시 찍으면 새 화면으로 바꿈
    fs.mkdirSync(folder, { recursive: true });
    const file = `${scene}.png`;
    const target = path.join(folder, file);
    fs.rmSync(target, { force: true });
    unity('capture', 'game_view', '--width', '1920', '--height', '1080', '--output-path', `${relativeFolder}/${file}`);
    if (!fs.existsSync(target)) {
        fail('화면을 저장하지 못했습니다.');
    }

    const list = readList();
    const old = list.find(shot => shot.file === file);
    if (old) {
        old.caption = caption;
    } else {
        list.push({ file, caption });
    }
    fs.writeFileSync(listPath, JSON.stringify(list, null, 2));
    console.log(target);
} else {
    const title = rest[0] ?? feature;
    const list = readList();
    if (list.length === 0) {
        fail(`찍은 화면이 없습니다: ${folder}`);
    }

    // Orca 채팅이 아니면 파일 경로만 알려 줌
    const chat = process.env.ORCA_CHAT_SCRATCH_DIR;
    if (!chat) {
        for (const shot of list) {
            console.log(`${shot.caption}: ${path.join(folder, shot.file)}`);
        }
        process.exit(0);
    }

    // 나중에 다시 찍어도 예전 답변의 화면이 바뀌지 않도록 새 이름으로 복사
    const id = `${feature}-${Date.now().toString(36)}`;
    const escape = text => text.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;');
    const figures = list.map(shot => {
        const copy = `${id}-${shot.file}`;
        fs.copyFileSync(path.join(folder, shot.file), path.join(chat, copy));
        return `<figure><figcaption>${escape(shot.caption)}</figcaption><img src="${copy}" alt="${escape(shot.caption)}"></figure>`;
    });
    fs.writeFileSync(path.join(chat, `${id}.html`), `<!DOCTYPE html>
<html lang="ko"><head><meta charset="utf-8"><title>${escape(title)}</title><style>
body{margin:0;background:var(--background,#fff);color:var(--foreground,#171717);font-family:var(--font-sans,sans-serif)}
figure{margin:0 0 24px}
figcaption{margin:0 0 8px;font-size:14px}
img{display:block;width:100%;border-radius:var(--radius,8px)}
</style></head><body>
${figures.join('\n')}
</body></html>
`);
    console.log(`::orca-visual{file="${id}.html" title="${title.replace(/["{}]/g, '')}"}`);
}
