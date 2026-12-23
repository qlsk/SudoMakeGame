// 커밋하지 않은 게임 스크립트를 UTF-8 BOM + CRLF로 맞춘다(기존 파일과 같은 형식)
const fs = require('fs');
const { execFileSync } = require('child_process');

const git = (cwd, ...args) => execFileSync('git', args, { cwd, encoding: 'utf8' });
const root = git(__dirname, 'rev-parse', '--show-toplevel').trim();

// 수정했거나 새로 만든 파일만 고른다(지운 파일은 제외)
const names = [
    ...git(root, 'diff', 'HEAD', '--name-only', '--diff-filter=d', '-z').split('\0'),
    ...git(root, 'ls-files', '--others', '--exclude-standard', '-z').split('\0'),
];
const targets = [...new Set(names)].filter(n => n.startsWith('Assets/01.Scripts/') && n.endsWith('.cs'));

let count = 0;
for (const name of targets) {
    const path = `${root}/${name}`;
    const before = fs.readFileSync(path);

    // UTF-8이 아니면 글자가 깨지므로 건드리지 않는다
    let text;
    try {
        text = new TextDecoder('utf-8', { fatal: true }).decode(before);
    } catch {
        console.error(`UTF-8이 아니어서 건너뜀: ${name}`);
        process.exitCode = 1;
        continue;
    }

    const after = Buffer.from('\ufeff' + text.replace(/\r?\n/g, '\r\n'), 'utf8');
    if (!before.equals(after)) {
        fs.writeFileSync(path, after);
        console.log(`수정: ${name}`);
        count++;
    }
}
console.log(`대상 ${targets.length}개 중 ${count}개 수정`);
