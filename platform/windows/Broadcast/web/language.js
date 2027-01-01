const words = {
    heading: ['直播布局', 'Stream overlay', '配信レイアウト', '방송 레이아웃'],
    online: ['已连接', 'Connected', '接続中', '연결됨'],
    offline: ['正在重连', 'Reconnecting', '再接続中', '다시 연결 중'],
    copy: ['复制 OBS 地址', 'Copy OBS URL', 'OBS URL をコピー', 'OBS 주소 복사'],
    live: ['实时', 'Live', 'ライブ', '실시간'],
    back: ['预览背景', 'Backdrop', '背景', '배경 미리보기'],
    reset: ['还原布局', 'Reset layout', '初期化', '초기화'],
    preview: ['示例画面 · 轨道和背景仅供预览', 'Sample data · Lanes and backdrop are preview only', 'サンプル · レーンと背景はプレビューのみ', '예시 화면 · 레인과 배경은 미리보기 전용'],
    actual: ['实时数据 · OBS 中背景透明', 'Live data · Transparent in OBS', 'ライブデータ · OBS では背景が透過されます', '실시간 데이터 · OBS에서는 배경이 투명합니다'],
    waiting: ['等待游戏开始', 'Waiting for a song', 'プレイ開始を待っています', '플레이 대기 중'],
    open: ['打开透明页 ↗', 'Open source ↗', '透過画面を開く ↗', '투명 화면 열기 ↗'],
    copyWs: ['复制 WS 地址', 'Copy WS URL', 'WS URL をコピー', 'WS 주소 복사'],
    copied: ['已复制', 'Copied', 'コピーしました', '복사했습니다'],
    select: ['地址已选中，请手动复制。', 'URL selected. Copy it manually.', '選択した URL をコピーしてください。', '선택된 주소를 복사하세요.'],
    guide: ['在 OBS 添加「浏览器」源，粘贴地址并设为 1920 × 1080。调整后重新复制地址。', 'Add a browser source in OBS, paste the URL and use 1920 × 1080. Copy a new URL after edits.', 'OBS のブラウザソースに URL を貼り、1920 × 1080 に設定してください。変更後は URL を再コピーします。', 'OBS 브라우저 소스에 주소를 붙여 넣고 1920 × 1080으로 설정하세요. 수정하면 새 주소를 복사하세요.'],
    layout: ['预设布局', 'Layout', 'プリセット', '프리셋'],
    stage: ['两侧', 'Sides', '両側', '양쪽'],
    bottom: ['底栏', 'Lower third', '下部', '하단'],
    analysis: ['训练', 'Practice', '練習', '연습'],
    widgets: ['组件', 'Widgets', 'パーツ', '위젯'],
    drag: ['在画面上拖动', 'Drag in preview', 'ドラッグで移動', '화면에서 드래그'],
    song: ['曲目信息', 'Song', '曲情報', '곡 정보'],
    score: ['分数与连击', 'Score and combo', 'スコアとコンボ', '점수와 콤보'],
    curve: ['难度进度条', 'Difficulty timeline', '難易度グラフ', '난이도 그래프'],
    keys: ['每轨按键频率', 'Keys and KPS', '打鍵と KPS', '레인별 KPS'],
    timing: ['近期偏差', 'Recent timing', '直近のずれ', '최근 오차'],
    target: ['目标与容错', 'Target and margin', '目標と余裕', '목표 및 여유'],
    run: ['本次练习', 'Practice session', '今回の練習', '이번 연습'],
    zoom: ['组件大小', 'Widget size', 'サイズ', '위젯 크기'],
    style: ['样式', 'Appearance', 'スタイル', '스타일'],
    color: ['强调色', 'Accent', 'アクセント', '강조색'],
    opacity: ['底色不透明度', 'Panel opacity', '背景の不透明度', '배경 불투명도']
};
const lang = new URLSearchParams(location.search).get('lang') || navigator.language;
const index = ['zh', 'en', 'ja', 'ko'].indexOf(lang.slice(0, 2));
document.documentElement.lang = ['zh-CN', 'en', 'ja', 'ko'][index] || 'en';
export const t = key => words[key][index] || words[key][1];
