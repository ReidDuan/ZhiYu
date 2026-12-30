// 仅用于 v1.3 E2E 的兼容垫片：在受限沙箱里，Node 以管道捕获子进程输出会 EPERM。
// 这里把 child_process.execFileSync 的 stdout/stderr 管道重定向到临时文件，再按原语义返回/抛错；
// 不改动任何被测工具，也不影响正常环境（管道与临时文件对同步调用语义等价）。
'use strict';
const cp = require('child_process');
const fs = require('fs');
const os = require('os');
const path = require('path');

if (!cp.__v13PipeShimInstalled) {
  const origExecFileSync = cp.execFileSync;

  cp.execFileSync = function execFileSync(file, args, options) {
    let argv = args;
    let opts = options;
    if (!Array.isArray(argv)) {
      opts = argv || {};
      argv = [];
    }
    opts = Object.assign({}, opts || {});
    const stdio = opts.stdio === undefined ? 'pipe' : opts.stdio;
    let needRedirect = false;
    if (stdio === 'pipe') needRedirect = true;
    else if (Array.isArray(stdio)) {
      for (let i = 0; i < 3; i++) {
        if (stdio[i] === 'pipe' || stdio[i] === undefined) needRedirect = true;
      }
    }
    if (!needRedirect) return origExecFileSync.call(cp, file, argv, opts);

    const arr = Array.isArray(stdio) ? stdio.slice() : [stdio, stdio, stdio];
    while (arr.length < 3) arr.push('pipe');
    const tmpDir = fs.mkdtempSync(path.join(os.tmpdir(), 'v13-shim-'));
    const outPath = path.join(tmpDir, 'stdout.bin');
    const errPath = path.join(tmpDir, 'stderr.bin');
    const outFd = fs.openSync(outPath, 'w');
    const errFd = fs.openSync(errPath, 'w');
    let stdoutPiped = false;
    let stderrPiped = false;
    for (let i = 0; i < 3; i++) {
      if (arr[i] === 'pipe' || arr[i] === undefined) {
        if (i === 0) arr[i] = 'ignore';
        else if (i === 1) { arr[i] = outFd; stdoutPiped = true; }
        else { arr[i] = errFd; stderrPiped = true; }
      }
    }
    for (let i = 3; i < arr.length; i++) {
      if (arr[i] === 'pipe' || arr[i] === undefined) arr[i] = 'ignore';
    }
    const encoding = opts.encoding;
    delete opts.encoding;
    opts.stdio = arr;

    let result;
    let error = null;
    try {
      result = origExecFileSync.call(cp, file, argv, opts);
    } catch (e) {
      error = e;
    }
    try { fs.closeSync(outFd); } catch { /* ignore */ }
    try { fs.closeSync(errFd); } catch { /* ignore */ }
    let out = Buffer.alloc(0);
    let err = Buffer.alloc(0);
    try { out = fs.readFileSync(outPath); } catch { /* ignore */ }
    try { err = fs.readFileSync(errPath); } catch { /* ignore */ }
    try { fs.rmSync(tmpDir, { recursive: true, force: true }); } catch { /* ignore */ }

    if (error) {
      if (stdoutPiped) error.stdout = encoding && encoding !== 'buffer' ? out.toString(encoding) : out;
      if (stderrPiped) error.stderr = encoding && encoding !== 'buffer' ? err.toString(encoding) : err;
      throw error;
    }
    if (!stdoutPiped) return result;
    return encoding && encoding !== 'buffer' ? out.toString(encoding) : out;
  };

  Object.defineProperty(cp, '__v13PipeShimInstalled', { value: true, enumerable: false });
}
