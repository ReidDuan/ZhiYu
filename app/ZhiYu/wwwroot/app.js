(function () {
    'use strict';

    var zh = {
        _mode: 'light',

        applyAppearance: function (theme, fontScale) {
            this._mode = (theme === 'light' || theme === 'eye' || theme === 'dark') ? theme : 'light';
            var large = fontScale === 'large';
            document.documentElement.dataset.font = large ? 'large' : 'standard';
            document.documentElement.style.fontSize = large ? '18px' : '16px';
            return this.resolveTheme();
        },

        resolveTheme: function () {
            var theme = (this._mode === 'dark' || this._mode === 'eye') ? this._mode : 'light';
            var root = document.documentElement;
            var meta = document.querySelector('meta[name="theme-color"]');
            if (theme === 'eye') {
                root.dataset.theme = 'eye';
                root.style.colorScheme = 'light';
                if (meta) meta.setAttribute('content', '#EDEAD9');
                return 'eye';
            }
            var dark = theme === 'dark';
            root.dataset.theme = dark ? 'dark' : 'light';
            root.style.colorScheme = dark ? 'dark' : 'light';
            if (meta) meta.setAttribute('content', dark ? '#111614' : '#F7F4ED');
            return dark ? 'dark' : 'light';
        },

        scrollToBottom: function (id, smooth) {
            var el = document.getElementById(id);
            if (!el) return;
            window.requestAnimationFrame(function () {
                window.requestAnimationFrame(function () {
                    try {
                        el.scrollTo({ top: el.scrollHeight, behavior: smooth === false ? 'auto' : 'smooth' });
                    } catch (e) {
                        el.scrollTop = el.scrollHeight;
                    }
                });
            });
        },

        scrollTop: function (id) {
            var el = document.getElementById(id);
            if (el) el.scrollTop = 0;
        },

        focusById: function (id) {
            window.setTimeout(function () {
                var el = document.getElementById(id);
                if (!el || el.disabled) return;
                try {
                    el.focus();
                    if (el.tagName === 'INPUT' && el.setSelectionRange && el.type !== 'password') {
                        el.setSelectionRange(el.value.length, el.value.length);
                    }
                } catch (e) { /* 某些输入类型不支持光标定位 */ }
            }, 140);
        },

        blurActive: function () {
            if (document.activeElement && document.activeElement.blur) document.activeElement.blur();
        },

        resetFileInput: function (id) {
            var el = document.getElementById(id);
            if (!el || el.tagName !== 'INPUT') return;
            try { el.value = ''; } catch (e) { /* 忽略：部分 WebView 不允许直接清空 file input */ }
        },

        // 纯本地图片压缩：最长边 1400px、JPEG 质量 0.84、透明背景填白。
        // 返回 JSON 字符串 { ok, dataUrl, width, height, sizeBytes } 或 { ok:false, error }。
        compressChatImage: function (dataUrl) {
            return new Promise(function (resolve) {
                var done = false;
                var timer = null;
                var fail = function (msg) {
                    if (done) return;
                    done = true;
                    if (timer) window.clearTimeout(timer);
                    resolve(JSON.stringify({ ok: false, error: msg || '图片处理失败' }));
                };
                if (!dataUrl || typeof dataUrl !== 'string') {
                    fail('图片数据无效');
                    return;
                }

                var img = new Image();
                timer = window.setTimeout(function () { fail('图片处理超时，请换一张图片重试'); }, 20000);
                img.onerror = function () { fail('无法读取图片，请确认文件未损坏'); };
                img.onload = function () {
                    if (done) return;
                    done = true;
                    window.clearTimeout(timer);
                    img.onload = img.onerror = null;
                    try {
                        var w = img.naturalWidth || img.width;
                        var h = img.naturalHeight || img.height;
                        if (!w || !h) { resolve(JSON.stringify({ ok: false, error: '无法识别图片尺寸' })); return; }
                        var max = 1400;
                        var scale = Math.min(1, max / Math.max(w, h));
                        var tw = Math.max(1, Math.round(w * scale));
                        var th = Math.max(1, Math.round(h * scale));
                        var canvas = document.createElement('canvas');
                        canvas.width = tw;
                        canvas.height = th;
                        var ctx = canvas.getContext('2d');
                        if (!ctx) { resolve(JSON.stringify({ ok: false, error: '当前环境不支持图片压缩' })); return; }
                        // JPEG 不支持透明通道，先铺白底避免透明区域变黑。
                        ctx.fillStyle = '#FFFFFF';
                        ctx.fillRect(0, 0, tw, th);
                        ctx.drawImage(img, 0, 0, tw, th);
                        var out = canvas.toDataURL('image/jpeg', 0.84);
                        if (!out || out.indexOf('data:image/jpeg;base64,') !== 0) {
                            resolve(JSON.stringify({ ok: false, error: '图片压缩失败' }));
                            return;
                        }
                        var b64 = out.substring(out.indexOf(',') + 1);
                        var pad = b64.charAt(b64.length - 1) === '='
                            ? (b64.charAt(b64.length - 2) === '=' ? 2 : 1) : 0;
                        var size = Math.max(0, Math.floor(b64.length * 3 / 4) - pad);
                        canvas.width = 1;
                        canvas.height = 1;
                        resolve(JSON.stringify({ ok: true, dataUrl: out, width: tw, height: th, sizeBytes: size }));
                    } catch (e) {
                        resolve(JSON.stringify({ ok: false, error: '图片处理失败，请换一张图片重试' }));
                    }
                };
                img.src = dataUrl;
            });
        }
    };

    window.zhiyu = zh;
})();
