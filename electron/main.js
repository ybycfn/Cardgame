// Electron 壳：内置零依赖静态服务器加载 Cocos web-desktop 构建产物
// （不能用 file:// 直接加载，Cocos 的资源请求会被跨域策略挡住）
const { app, BrowserWindow, Menu, screen } = require('electron');
const http = require('http');
const fs = require('fs');
const path = require('path');

const ROOT = path.join(__dirname, 'app');
const MIME = {
    '.html': 'text/html; charset=utf-8',
    '.js': 'text/javascript',
    '.mjs': 'text/javascript',
    '.css': 'text/css',
    '.json': 'application/json',
    '.png': 'image/png',
    '.jpg': 'image/jpeg',
    '.webp': 'image/webp',
    '.astc': 'application/octet-stream',
    '.bin': 'application/octet-stream',
    '.wasm': 'application/wasm',
    '.mp3': 'audio/mpeg',
    '.ttf': 'font/ttf',
    '.ico': 'image/x-icon',
};

function startServer(onReady) {
    const server = http.createServer((req, res) => {
        try {
            let urlPath = decodeURIComponent(req.url.split('?')[0]);
            if (urlPath === '/') urlPath = '/index.html';
            const filePath = path.join(ROOT, urlPath);
            // 防目录穿越
            if (!filePath.startsWith(ROOT) || !fs.existsSync(filePath) || fs.statSync(filePath).isDirectory()) {
                res.writeHead(404);
                res.end('Not Found');
                return;
            }
            res.writeHead(200, { 'Content-Type': MIME[path.extname(filePath).toLowerCase()] || 'application/octet-stream' });
            fs.createReadStream(filePath).pipe(res);
        } catch (e) {
            res.writeHead(500);
            res.end(String(e));
        }
    });
    server.listen(0, '127.0.0.1', () => {
        console.log('[cardgame] serving on port', server.address().port);
        onReady(server.address().port);
    });
}

app.whenReady().then(() => {
    Menu.setApplicationMenu(null);
    startServer((port) => {
        // Windows 常见 125%/150% 显示缩放下，逻辑分辨率可能只有 1536x864 甚至 1280x720，
        // 写死 1600x900 会让窗口两侧挂到屏幕外。按工作区缩一个装得下的 16:9 尺寸。
        const { width: areaW, height: areaH } = screen.getPrimaryDisplay().workAreaSize;
        const scale = Math.min((areaW * 0.92) / 1600, (areaH * 0.92) / 900, 1);
        const win = new BrowserWindow({
            width: Math.round(1600 * scale),
            height: Math.round(900 * scale),
            minWidth: 960,
            minHeight: 540,
            center: true,
            useContentSize: true,
            autoHideMenuBar: true,
            title: '卡牌肉鸽 Demo',
            backgroundColor: '#0a080c',
            webPreferences: { contextIsolation: true },
        });
        win.loadURL(`http://127.0.0.1:${port}/index.html`);
    });
});

app.on('window-all-closed', () => app.quit());
