# 「日序」v1.1 E2E 基础工具（旧 v1.0 冒烟已废止）

本目录由 QA 独立维护，只操作 `com.codingwork.rixu`「日序」。产品已按用户纠正重写为 **v1.1**；v1.0 的“每日 10 段定时、开始结束成对、严格小于、最后结束/仅无时间零点结算、旧排序、200/211 总量”等预期与 **S01–S14 旧冒烟流程全部废止**，不可再运行或引用为验收证据。

## 1. 当前状态（2026-12-27 10:50 后）

- **v1.1 尚未执行。** 新版 PRD/验收于 10:50 落盘，客户端源码正在同步修改；QA 没有 v1.1 APK 路径/大小/SHA-256/版本/签名信息，也没有新设备执行授权。`ACCEPTANCE-MATRIX.md` 49 条 P0 + 5 条 P1 全为 `NOT RUN`。
- 旧 v1.0 debug 包（`13ff0831…edf5`）上的 10:30–10:35 部分实测、旧 `S01–S14`、旧定位器和 `team/qa/evidence/explore/`、`ui-inspect-*.xml` 仅保留为历史调试证据，**不作 v1.1 任何 AC 证据**。
- [locators.json](locators.json)：`requirement_version=1.1`、`locators={}`、`execution_ready=false`、`flow_implemented=false`，列出开始/结束/期限/全局 Q/首屏统计等新适配器待办。v1.0 定位器已全部移除。
- [rixu_e2e.py](rixu_e2e.py)：v1.0 `SmokeFlow` 已删除；现只保留通用 ADB + UIAutomator 安全辅助层、只读 `doctor`/`dump`、离线 `self-test`、v1.1 规划 `run --dry-run`。`run --execute` 一律在预检处停止（exit 3），不调用设备输入、不清数据。
- 已跑：`self-test`（合成 XML/bounds/定位/安全门，不调用 ADB）、`run --dry-run`、`--help`。尚未在设备上跑任何 v1.1 新流程。

## 2. 文件

| 文件 | 用途 |
| --- | --- |
| [rixu_e2e.py](rixu_e2e.py) | 仅标准库：ADB 客户端（动态解析 MAUI launcher、只读数据、键盘/输入安全辅助、只读 UI dump）、XML/bounds/定位器解析、安全预检、v1.1 规划 |
| [locators.json](locators.json) | v1.1 空定位契约与适配器待办；`flow_implemented=false`、`execution_ready=false` |
| [tests/e2e 的 v1.1 证据目录占位] | 未来实际运行写入 `team/qa/evidence/<v1.1-run-id>/`；当前尚无 v1.1 证据 |

旧 `fixtures/sample_ui.xml` 已不再用于自测（合成夹具内置脚本），避免把旧界面当现行契约。

## 3. 用法与安全

```powershell
python tests/e2e/rixu_e2e.py --help
python tests/e2e/rixu_e2e.py self-test
python tests/e2e/rixu_e2e.py run --dry-run
python tests/e2e/rixu_e2e.py doctor --serial emulator-5554
python tests/e2e/rixu_e2e.py dump --serial emulator-5554 --limit 80 --output team/qa/evidence/v1.1-ui-dump.xml
python tests/e2e/rixu_e2e.py run --execute --reset    # 当前必被拦截（exit 3），不接触设备
```

- ADB 解析：`--adb` → `RIXU_ADB` → PATH → 默认 `E:\APP\Coding WORK\Toolchains\android-sdk\platform-tools\adb.exe`；设备默认 `emulator-5554`。
- 退出码：`0` 自测/只读 DryRun 成功；`1` 自测失败；`2` doctor/dump 阻塞；`3` run 被安全预检拦截。
- **不安装/更新 APK、不改系统时间/时区、不清数据、不撤销/授予权限、不安装第三方应用。** `--execute` 目前只是保留参数，因 `readiness_problems()` 必含 `flow_implemented=false`/`execution_ready=false`/无定位器，永远返回 BLOCKED；未来实现 v1.1 流程后仍需单独评审解除安全门。
- 本工具所有点击若将来启用，只会取实时 UI dump 中定位节点 `bounds` 的几何中心；不存在屏幕像素坐标常量。自动文本只允许安全 ASCII 标题 `^[A-Za-z0-9][A-Za-z0-9._-]{0,79}$`，中文/emoji/空格请用真实输入法或 CUA；不装 ADBKeyboard。`set_text`/输入后的键盘用 `dumpsys input_method mInputShown` 守卫式 Back，避免误关表单。
- `doctor`/`dump` 是只读；即使设备上有旧 v1.0 包，也只能读指纹/节点作历史参考，不能当新包验收。

## 4. v1.1 规划步骤（尚未实现，不等于脚本已覆盖）

`run --dry-run` 打印 V01–V11 规划，仅用于评审自动化范围，未发出 ADB 调用：

| 规划 | 目标 | 关联 AC |
| --- | --- | --- |
| V01 | v1.1 APK 指纹/设备/权限核对 | AC-01/02/34 |
| V02 | 清数据首启、四页签与新设置说明 | AC-01/29 |
| V03 | 选 T+1，加全空字段普通事项 | AC-04/08 |
| V04 | 可选开始/结束/期限组合、期限升序/重复/第10后禁用与服务拒绝 | AC-05/07/09 |
| V05 | 完成/撤回与首屏“已过 N 个期限”统计；不锁日/不写记录/无系统通知 | AC-47/48/49 |
| V06 | 全局 Q=22:00，改未来延后、改到已过时刻立即结算 | AC-13/17/18 |
| V07 | 到 Q 结算/锁定，记录全字段/最终状态 | AC-13/22/48 |
| V08 | 空目标复制含期限，非空/双击/并发保护 | AC-36/37/39/40 |
| V09 | 范围 30→10 与阻挡缩短/数据保留 | AC-42/43/44 |
| V10 | 提醒时间/开关/权限拒绝与恢复；与 Q/期限独立 | AC-29/34 |
| V11 | 强停冷启/整机重启持久化新字段、期限顺序、Q、提醒 | AC-03/19/29 |

**完整验收仍以 `team/qa/ACCEPTANCE-MATRIX.md`（v1.1 产品 49 P0 + 5 P1）为准；当前没有任何自动化/手工 PASS。**

## 5. 新版执行前必须重做的 UI 契约

1. Lead 提供 **v1.1** 候选 APK 路径、大小、SHA-256、versionName/versionCode、签名/debuggable，授权专用模拟器执行窗口；不得用旧 v1.0 包或旧哈希。
2. 用 `dump` 抓 v1.1 新页面并冻结新文本/资源 ID/content-desc/bounds：新增/编辑页具有“开始与结束时间（可选）”、开始/结束各自开关与时间选择器、“完成期限”列表、`0 / 10` 计数和“＋ 添加完成期限”、第 10 个后按钮禁用；设置页新增“每日结算时间/每日结算时间选择器”；今日/计划有两区及“已过 N 个期限”统计、每条期限已过标记；记录详情含全部字段/期限。
3. 逐项实现并实测适配器：开始/结束开关与时间选择、期限增删/乱序输入/重复与第 11 个边界、全局 Q 设置到过去/未来后立即复核、完成/撤回后统计变化、只读数据取证。`locators.json` 的 `pending_adapters` 清空且全部 v1.1 新 locators confirmed 前不执行。
4. 实现 v1.1 `flow_implemented=true` 并完成评审；只有这时才可修改 `execution_ready`。当前 v1.1 规划中的 V06–V11 是设计目标，不能冒充已实现。
5. 用真实 v1.1 证据更新矩阵/FINDINGS。旧 v1.0 证据只归档，不复制成 v1.1 通过。

## 6. 必须人工/专项覆盖（脚本未自动实现）

- AC-08 的 26 个带时间/期限事项、AC-10 的 206 项批量；期限第 11 个/重复在 UI 禁用后的服务端整体拒绝；AC-40 12 项（2 项各 10 期限）全部复制、再加第 11 个期限拒绝。
- AC-11 完整顺序 C→B→G→D→A→E 及 B/G 同键稳定；两区“时间安排/随时开始”。
- AC-47–49 期限到期时间线：10:00→10:01:05→10:03:05、完成清除/撤回恢复、首屏统计 N（同一事项多个期限各计1，B 无期限不计）；Q=22 前无记录、22 后才锁定记录；关闭过期限未到 Q 再开派生，到 Q 再开补结算。
- AC-17/18 Q 改未来（22→23）延后、改过去（10:10 改 09:00）同操作立即结算；默认 Q=00 次日零点；已结算改 Q 不重开。
- AC-30–35 真实系统通知：后台/最近任务划掉/重启后 H+2 内一条、明日已安排不发送、关闭/改时/不补发/权限拒绝/测试提醒；与 Q、期限独立，期限不发通知。
- AC-36–40 复制含开始/结束/期限、目标日过期重算、非空/双击/并发原子；AC-41–46 范围/30 天/阻挡/窗口滑移；AC-P1-01–05（若实现）。
- 无障碍/中文真实 IME/emoji/字号/小屏/离线/权限清单、强停/整机重启、最终 Release（由 Lead 负责签名/最终验收）。未授权新设备窗口时标 BLOCKED/待执行，不写 PASS。
