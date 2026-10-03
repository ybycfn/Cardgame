#!/bin/bash
# 一键出 Windows 试玩包：Cocos 构建 → 拷进 Electron 壳 → 交叉打 zip
set -e
cd "$(dirname "$0")"
CREATOR="/Applications/Cocos/Creator/3.8.8/CocosCreator.app/Contents/MacOS/CocosCreator"

echo "==> [1/3] Cocos 构建 web-desktop"
# 放个时间基准：编辑器正开着同一项目时，CLI 会静默跳过构建，
# 只判断 index.html 存在的话，旧产物会直接蒙混过关打进包里。
MARKER=$(mktemp)
"$CREATOR" --project "$PWD" --build "platform=web-desktop;debug=false" > /tmp/cocos-build.log 2>&1 || true
[ -f build/web-desktop/index.html ] || { echo "构建失败：未找到 build/web-desktop/index.html（日志 /tmp/cocos-build.log）"; rm -f "$MARKER"; exit 1; }
if [ ! build/web-desktop/index.html -nt "$MARKER" ]; then
    rm -f "$MARKER"
    echo "构建未产出新文件——产物还是上一次的旧版本。"
    echo "多半是 Cocos 编辑器正开着本项目占用了工程，请先完全退出编辑器再重跑。"
    echo "（日志见 /tmp/cocos-build.log）"
    exit 1
fi
rm -f "$MARKER"

echo "==> [2/3] 同步产物到 electron/app"
rm -rf electron/app
mkdir -p electron/app
cp -R build/web-desktop/ electron/app/

# Cocos web-desktop 默认把画布锁成固定尺寸的居中盒子（cc_exact_fit_screen="false"），
# 画布不跟随窗口，比例又跟设计分辨率 1920x1080 对不上，两侧会被裁掉。
# 这里改成铺满窗口，并去掉页面上多余的标题/页脚。
sed -i '' \
  -e 's|<div id="GameDiv"[^>]*>|<div id="GameDiv" cc_exact_fit_screen="true" style="width:100%;height:100%">|' \
  electron/app/index.html
grep -q 'cc_exact_fit_screen="true"' electron/app/index.html || { echo "适配屏幕补丁未生效，检查 index.html 结构"; exit 1; }

# 盖掉模板自带的白底/边框/圆角（避免 100% 宽高加 5px 边框撑出滚动条），
# 并隐藏模板的标题/页脚。用 CSS 而不是删行：footer 是多行标签，删行会留下残缺 DOM。
cat >> electron/app/style.css <<'CSS'

/* --- Electron 壳适配（由 build-win.sh 追加） --- */
html, body {
  width: 100%; height: 100%;
  margin: 0; overflow: hidden;
  background-color: #0a080c;
}
#GameDiv {
  width: 100% !important; height: 100% !important;
  margin: 0 !important; border: 0 !important;
  border-radius: 0 !important; box-shadow: none !important;
}
.header, .footer { display: none !important; }
CSS

echo "==> [3/3] electron-builder 打 Windows 包（首次会下载 Electron，需几分钟）"
cd electron
[ -d node_modules ] || npm install --no-audit --no-fund
npx electron-builder --win zip --x64

echo ""
echo "✅ 完成！Windows 试玩包在 electron/dist/ 下（zip），发给对方解压后双击 CardGameDemo.exe 即玩。"
