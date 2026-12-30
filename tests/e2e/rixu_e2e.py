#!/usr/bin/env python3
"""日序 v1.1 Android E2E 基础工具（仅标准库）。

状态：v1.0 冒烟流程已废止，等待 v1.1 UI dump 重新冻结定位器/流程。
本文件只保留安全、可复用的 ADB + UIAutomator XML 辅助层、只读诊断、DryRun 规划。
`run --execute` 在 v1.1 流程实现/契约确认前一律被预检拦截，不发送输入、不清数据。
"""
from __future__ import annotations

import argparse
import json
import os
import re
import shutil
import subprocess
import sys
import time
import xml.etree.ElementTree as ET
from dataclasses import dataclass
from pathlib import Path
from typing import Any, Mapping, Sequence

try:
    sys.stdout.reconfigure(encoding="utf-8", errors="replace")
    sys.stderr.reconfigure(encoding="utf-8", errors="replace")
except (AttributeError, OSError, ValueError):
    pass

ROOT = Path(__file__).resolve().parents[2]
HERE = Path(__file__).resolve().parent
DEFAULT_LOCATORS = HERE / "locators.json"
DEFAULT_EVIDENCE = ROOT / "team" / "qa" / "evidence"
DEFAULT_ADB = Path(r"E:\APP\Coding WORK\Toolchains\android-sdk\platform-tools\adb.exe")
DEFAULT_SERIAL = "emulator-5554"
PACKAGE = "com.codingwork.rixu"
SAFE_INPUT_RE = re.compile(r"^[A-Za-z0-9][A-Za-z0-9._-]{0,79}$")
BOUNDS_RE = re.compile(r"^\[(-?\d+),(-?\d+)\]\[(-?\d+),(-?\d+)\]$")
PLACEHOLDER_RE = re.compile(r"\{([A-Za-z_][A-Za-z0-9_]*)\}")


class E2EError(RuntimeError):
    """可预期的测试/定位失败。"""


class BlockedError(E2EError):
    """环境、契约或授权前置未满足，不是产品失败。"""


class AdbError(E2EError):
    """ADB 命令失败或设备不可用。"""


def _decode(data: bytes) -> str:
    return data.decode("utf-8", errors="replace")


def _norm(text: str | None) -> str:
    return " ".join((text or "").replace("\xa0", " ").split())


@dataclass(frozen=True)
class Bounds:
    left: int
    top: int
    right: int
    bottom: int

    @classmethod
    def parse(cls, value: str) -> "Bounds":
        match = BOUNDS_RE.match(value or "")
        if not match:
            raise E2EError(f"UI 节点 bounds 非法：{value!r}")
        left, top, right, bottom = (int(item) for item in match.groups())
        if right <= left or bottom <= top:
            raise E2EError(f"UI 节点 bounds 为空或反向：{value!r}")
        return cls(left, top, right, bottom)

    @property
    def center(self) -> tuple[int, int]:
        return ((self.left + self.right) // 2, (self.top + self.bottom) // 2)


@dataclass(frozen=True)
class UIElement:
    text: str
    resource_id: str
    class_name: str
    package: str
    content_desc: str
    checkable: bool
    checked: bool
    clickable: bool
    enabled: bool
    scrollable: bool
    selected: bool
    bounds: Bounds
    index: int = 0

    @classmethod
    def from_attrs(cls, attrs: Mapping[str, str], ordinal: int) -> "UIElement":
        def flag(name: str, default: str = "false") -> bool:
            return attrs.get(name, default).strip().lower() == "true"

        return cls(
            text=attrs.get("text", "") or "", resource_id=attrs.get("resource-id", "") or "",
            class_name=attrs.get("class", "") or "", package=attrs.get("package", "") or "",
            content_desc=attrs.get("content-desc", "") or "", checkable=flag("checkable"),
            checked=flag("checked"), clickable=flag("clickable"), enabled=flag("enabled", "true"),
            scrollable=flag("scrollable"), selected=flag("selected"),
            bounds=Bounds.parse(attrs.get("bounds", "")), index=ordinal,
        )

    def brief(self) -> str:
        parts = [f"#{self.index}", self.class_name or "?"]
        for name, value in (("text", self.text), ("desc", self.content_desc), ("rid", self.resource_id)):
            if value:
                parts.append(f"{name}={value!r}")
        parts += [f"clickable={self.clickable}", f"enabled={self.enabled}", f"checked={self.checked}"]
        parts.append(f"bounds={self.bounds.left},{self.bounds.top},{self.bounds.right},{self.bounds.bottom}")
        return " ".join(parts)


def format_literal(template: str, variables: Mapping[str, str] | None) -> str:
    """只替换 {标识符}，不破坏正则量词（如 \\d{2}）。"""
    values = dict(variables or {})

    def repl(match: re.Match[str]) -> str:
        key = match.group(1)
        if key not in values:
            raise E2EError(f"定位器模板缺少变量 {{{key}}}：{template!r}")
        return str(values[key])

    return PLACEHOLDER_RE.sub(repl, template)


@dataclass(frozen=True)
class Candidate:
    original: Mapping[str, Any]

    def matches(self, element: UIElement, variables: Mapping[str, str] | None = None) -> bool:
        spec = {k: (format_literal(v, variables) if isinstance(v, str) else v) for k, v in self.original.items()}
        text, desc, rid = _norm(element.text), _norm(element.content_desc), element.resource_id
        for key, actual in (("text", text), ("content_desc", desc)):
            if key in spec and actual != _norm(str(spec[key])):
                return False
        for key, actual in (("text_contains", text), ("content_desc_contains", desc)):
            if key in spec and _norm(str(spec[key])) not in actual:
                return False
        for key, actual in (("text_regex", text), ("content_desc_regex", desc)):
            if key in spec and re.search(str(spec[key]), actual) is None:
                return False
        if "resource_id" in spec and rid != str(spec["resource_id"]):
            return False
        if "resource_id_suffix" in spec and not rid.endswith(str(spec["resource_id_suffix"])):
            return False
        if "resource_id_contains" in spec and str(spec["resource_id_contains"]) not in rid:
            return False
        if "class_contains" in spec and str(spec["class_contains"]) not in element.class_name:
            return False
        for key, actual in (("clickable", element.clickable), ("enabled", element.enabled), ("checked", element.checked), ("selected", element.selected)):
            if key in spec and bool(spec[key]) != actual:
                return False
        return True


class UISnapshot:
    def __init__(self, raw_xml: str, elements: list[UIElement]):
        self.raw_xml = raw_xml
        self.elements = elements

    @classmethod
    def parse(cls, raw_xml: str) -> "UISnapshot":
        if not isinstance(raw_xml, str) or "<hierarchy" not in raw_xml:
            raise E2EError("uiautomator dump 不是有效 hierarchy XML")
        start = raw_xml.find("<?xml")
        if start < 0:
            start = raw_xml.find("<hierarchy")
        if start < 0:
            raise E2EError("uiautomator dump 缺少 XML 起点")
        xml_text = raw_xml[start:].strip()
        try:
            root = ET.fromstring(xml_text)
        except ET.ParseError as exc:
            raise E2EError(f"UIAutomator XML 解析失败：{exc}") from exc
        elements = [UIElement.from_attrs(node.attrib, ordinal) for ordinal, node in enumerate(root.iter("node"))]
        if not elements:
            raise E2EError("UIAutomator dump 中没有任何 node")
        return cls(xml_text, elements)

    def find(self, spec: Mapping[str, Any], variables: Mapping[str, str] | None = None) -> list[UIElement]:
        candidate = Candidate(spec)
        return [element for element in self.elements if candidate.matches(element, variables)]

    def brief(self, limit: int = 30) -> str:
        lines = [element.brief() for element in self.elements[:limit]]
        if len(self.elements) > limit:
            lines.append(f"... 共 {len(self.elements)} 个节点，仅显示前 {limit} 个")
        return "\n".join(lines)


ALLOWED_CANDIDATE_KEYS = {
    "text", "text_contains", "text_regex", "content_desc", "content_desc_contains", "content_desc_regex",
    "resource_id", "resource_id_suffix", "resource_id_contains", "class_contains",
    "clickable", "enabled", "checked", "selected", "index",
}


class LocatorBook:
    """v1.1 的定位契约。当前通常为空，等待真实 UI dump 后填入。"""

    def __init__(self, data: Mapping[str, Any], path: Path):
        self.data = data
        self.path = path
        self.package = str(data.get("package", ""))
        self.data_file = str(data.get("data_file", "files/rixu-data.json"))
        self.execution_ready = bool(data.get("execution_ready", False))
        self.flow_implemented = bool(data.get("flow_implemented", False))
        self.pending_adapters = [str(item) for item in data.get("pending_adapters", [])]
        locators = data.get("locators", {})
        if not isinstance(locators, dict):
            raise E2EError("locators.json 的 locators 必须是对象（可为空，等待 v1.1 UI dump）")
        self._locators: dict[str, Mapping[str, Any]] = {}
        for key, entry in locators.items():
            if not isinstance(entry, dict) or not isinstance(entry.get("candidates"), list) or not entry["candidates"]:
                raise E2EError(f"定位器 {key} 缺少非空 candidates")
            if not isinstance(entry.get("confirmed"), bool):
                raise E2EError(f"定位器 {key} 缺少布尔 confirmed（不能用字符串）")
            for pos, candidate in enumerate(entry["candidates"], 1):
                if not isinstance(candidate, dict) or not candidate:
                    raise E2EError(f"定位器 {key} 第 {pos} 个候选必须为非空对象")
                unknown = set(candidate) - ALLOWED_CANDIDATE_KEYS
                if unknown:
                    raise E2EError(f"定位器 {key} 候选含不支持字段：{sorted(unknown)}")
                if not (set(candidate) - {"index"}):
                    raise E2EError(f"定位器 {key} 候选至少要有一个匹配条件")
            self._locators[key] = entry

    @classmethod
    def load(cls, path: Path = DEFAULT_LOCATORS) -> "LocatorBook":
        try:
            data = json.loads(path.read_text(encoding="utf-8"))
        except FileNotFoundError as exc:
            raise BlockedError(f"定位器配置不存在：{path}") from exc
        except json.JSONDecodeError as exc:
            raise BlockedError(f"定位器配置 JSON 非法：{exc}") from exc
        return cls(data, path)

    @property
    def keys(self) -> list[str]:
        return list(self._locators)

    def unresolved_keys(self) -> list[str]:
        return [key for key, entry in self._locators.items() if not bool(entry["confirmed"])]

    def readiness_problems(self) -> list[str]:
        problems: list[str] = []
        if str(self.data.get("requirement_version")) != "1.1":
            problems.append("locators.json 未声明 requirement_version=1.1（v1.0 契约不可复用）")
        if not self.flow_implemented:
            problems.append("flow_implemented=false：v1.1 冒烟流程尚未实现，只保留规划/DryRun")
        if not self.execution_ready:
            problems.append("execution_ready=false：v1.1 真实 UI 契约尚未冻结")
        if not self._locators:
            problems.append("locators 为空：必须先抓取 v1.1 真实 UI dump 并建立新定位器")
        unresolved = self.unresolved_keys()
        if unresolved:
            problems.append(f"仍有 {len(unresolved)} 个 v1.1 定位器 confirmed=false：" + ", ".join(unresolved))
        if self.pending_adapters:
            problems.append("仍有未完成适配器：" + "；".join(self.pending_adapters))
        return problems

    def resolve(self, snapshot: UISnapshot, key: str, variables: Mapping[str, str] | None = None) -> UIElement:
        entry = self._locators.get(key)
        if entry is None:
            raise E2EError(f"locators.json 缺少 v1.1 定位器：{key}")
        for pos, raw in enumerate(entry["candidates"], 1):
            matches = snapshot.find(raw, variables)
            index = raw.get("index")
            if index is not None:
                if index < len(matches):
                    return matches[index]
                continue
            if len(matches) == 1:
                return matches[0]
            if len(matches) > 1:
                raise E2EError(f"定位器 {key} 第 {pos} 候选匹配 {len(matches)} 个节点，拒绝盲选："
                               + " | ".join(e.brief() for e in matches[:5]))
        raise E2EError(f"当前界面找不到定位器 {key}")


def resolve_adb(explicit: str | None) -> Path:
    for value in (explicit, os.environ.get("RIXU_ADB"), shutil.which("adb"), str(DEFAULT_ADB)):
        if value and Path(value).expanduser().is_file():
            return Path(value).expanduser().resolve()
    raise BlockedError("找不到 adb；用 --adb 或 RIXU_ADB 指定")


class AdbClient:
    """安全辅助层：定位后只点 bounds 中心；不安装 APK、不改系统时间。"""

    def __init__(self, executable: Path, serial: str, package: str = PACKAGE, data_file: str = "files/rixu-data.json"):
        self.executable, self.serial, self.package, self.data_file = Path(executable), serial, package, data_file

    def run(self, args: Sequence[str], *, check: bool = True, serial: bool = True, timeout: float = 30.0) -> subprocess.CompletedProcess[bytes]:
        cmd = [str(self.executable)] + (["-s", self.serial] if serial else []) + [str(x) for x in args]
        try:
            result = subprocess.run(cmd, stdout=subprocess.PIPE, stderr=subprocess.PIPE, timeout=timeout)
        except FileNotFoundError as exc:
            raise BlockedError(f"ADB 不存在：{self.executable}") from exc
        except subprocess.TimeoutExpired as exc:
            raise AdbError(f"ADB 超时（{timeout:g}s）：{' '.join(cmd)}") from exc
        if check and result.returncode != 0:
            raise AdbError(f"ADB 失败 exit={result.returncode}：{' '.join(cmd)}\n{_decode(result.stdout).strip()}\n{_decode(result.stderr).strip()}")
        return result

    def shell(self, *args: Any, check: bool = True, timeout: float = 30.0) -> subprocess.CompletedProcess[bytes]:
        return self.run(["shell", *[str(x) for x in args]], check=check, timeout=timeout)

    def shell_text(self, *args: Any, check: bool = True, timeout: float = 30.0) -> str:
        return _decode(self.shell(*args, check=check, timeout=timeout).stdout).strip()

    def prop(self, name: str) -> str:
        return self.shell_text("getprop", name)

    def state(self) -> str:
        result = self.run(["get-state"], check=False, serial=True, timeout=10)
        return _decode(result.stdout).strip() if result.returncode == 0 else "unavailable"

    def require_online(self) -> None:
        if self.state() != "device":
            raise BlockedError(f"设备 {self.serial} 当前不是已授权的 device")
        if self.prop("sys.boot_completed") != "1":
            raise BlockedError(f"设备 {self.serial} 尚未完成开机")

    def device_date(self) -> str:
        value = self.shell_text("date", "+%Y-%m-%d")
        if not re.fullmatch(r"\d{4}-\d{2}-\d{2}", value):
            raise BlockedError(f"无法解析设备日期：{value!r}")
        return value

    def package_installed(self) -> bool:
        result = self.shell("pm", "path", self.package, check=False, timeout=15)
        return result.returncode == 0 and "package:" in _decode(result.stdout)

    def package_fingerprint(self) -> dict[str, str]:
        info = {"package": self.package}
        info["apk_paths"] = _decode(self.shell("pm", "path", self.package, check=False).stdout).strip().replace("\n", "; ")
        dump = _decode(self.shell("dumpsys", "package", self.package, check=False).stdout)
        for key, pattern in {
            "versionName": r"\bversionName=([^\s]+)", "versionCode": r"\bversionCode=(\d+)",
            "lastUpdateTime": r"\blastUpdateTime=(.+)", "firstInstallTime": r"\bfirstInstallTime=(.+)",
        }.items():
            match = re.search(pattern, dump)
            if match:
                info[key] = match.group(1).strip()
        info["debuggable"] = "true" if re.search(r"\bDEBUGGABLE\b", dump) else "false/unknown"
        info["granted_notifications"] = "true" if re.search(r"android\.permission\.POST_NOTIFICATIONS: granted=true", dump) else "false/unknown"
        return info

    def launcher_component(self) -> str:
        # MAUI 的 Java 名通常是 crc...MainActivity，不能硬编码 .MainActivity。
        result = self.shell("cmd", "package", "resolve-activity", "--brief", "-a", "android.intent.action.MAIN",
                            "-c", "android.intent.category.LAUNCHER", self.package, check=False, timeout=15)
        for line in reversed(_decode(result.stdout).splitlines()):
            value = line.strip()
            if value.startswith(self.package + "/") and " " not in value:
                return value
        return f"{self.package}/.MainActivity"

    def force_stop(self) -> None:
        self.shell("am", "force-stop", self.package)
        time.sleep(0.8)

    def launch(self) -> None:
        self.force_stop()
        component = self.launcher_component()
        result = self.shell("am", "start", "-W", "-n", component, check=False, timeout=30)
        output = _decode(result.stdout) + "\n" + _decode(result.stderr)
        if result.returncode != 0 or "Status: ok" not in output or "Error:" in output:
            raise AdbError(f"启动 {component} 失败：\n{output.strip()}")

    def clear_app_data(self) -> None:
        if "Success" not in self.shell_text("pm", "clear", self.package):
            raise AdbError(f"清除 {self.package} 数据失败")

    def revoke_notification_permission(self) -> None:
        self.shell("pm", "revoke", self.package, "android.permission.POST_NOTIFICATIONS", check=False)
        time.sleep(0.3)

    def read_app_data(self) -> dict[str, Any]:
        result = self.run(["exec-out", "run-as", self.package, "cat", self.data_file], check=False, timeout=20)
        raw = _decode(result.stdout).strip()
        if result.returncode != 0:
            raise BlockedError("run-as 只读数据不可用：" + (_decode(result.stderr).strip() or "非 debuggable/无文件"))
        try:
            parsed = json.loads(raw)
        except json.JSONDecodeError as exc:
            raise E2EError(f"应用数据不是完整 JSON：{exc}") from exc
        if not isinstance(parsed, dict):
            raise E2EError("应用数据根节点不是对象")
        return parsed

    def ui_dump(self, *, retries: int = 3, delay: float = 0.7) -> UISnapshot:
        remote = "/sdcard/rixu-e2e-window.xml"
        last = ""
        for attempt in range(1, retries + 1):
            out = self.shell("uiautomator", "dump", remote, check=False, timeout=25)
            text = _decode(out.stdout) + " " + _decode(out.stderr)
            if out.returncode == 0 and "ERROR:" not in text and "Exception" not in text:
                cat = self.run(["exec-out", "cat", remote], check=False, timeout=20)
                raw = _decode(cat.stdout)
                if cat.returncode == 0 and "<hierarchy" in raw:
                    try:
                        return UISnapshot.parse(raw)
                    except E2EError as exc:
                        last = str(exc)
                else:
                    last = raw[:160]
            else:
                last = text.strip()
            if attempt < retries:
                time.sleep(delay)
        raise E2EError(f"无法获得稳定 UIAutomator dump：{last}")

    def screenshot(self) -> bytes:
        result = self.run(["exec-out", "screencap", "-p"], timeout=30)
        if not result.stdout.startswith(b"\x89PNG\r\n\x1a\n"):
            raise E2EError("screencap 输出不是 PNG")
        return result.stdout

    def tap(self, x: int, y: int) -> None:
        self.shell("input", "tap", str(int(x)), str(int(y)))

    def keyevents(self, *codes: int) -> None:
        values = [str(code) for code in codes]
        for start in range(0, len(values), 20):
            self.shell("input", "keyevent", *values[start:start + 20])

    def input_ascii(self, value: str) -> None:
        validate_input_text(value)
        self.shell("input", "text", value)

    def is_ime_shown(self) -> bool:
        text = self.shell_text("dumpsys", "input_method", check=False, timeout=15)
        match = re.search(r"\bmInputShown=(true|false)\b", text)
        return bool(match and match.group(1) == "true")

    def hide_keyboard(self) -> None:
        if self.is_ime_shown():
            self.shell("input", "keyevent", "4", check=False)
            time.sleep(0.35)


def validate_input_text(value: str) -> None:
    if not isinstance(value, str) or not SAFE_INPUT_RE.fullmatch(value):
        raise BlockedError("本工具只用安全 ASCII 标题 ^[A-Za-z0-9][A-Za-z0-9._-]{0,79}$；中文/emoji 请人工或 CUA 输入")


def list_devices(adb: Path) -> list[dict[str, str]]:
    try:
        result = subprocess.run([str(adb), "devices", "-l"], stdout=subprocess.PIPE, stderr=subprocess.PIPE, timeout=15)
    except (FileNotFoundError, subprocess.TimeoutExpired) as exc:
        raise BlockedError(f"ADB 无法列出设备：{exc}") from exc
    devices: list[dict[str, str]] = []
    for line in _decode(result.stdout).splitlines()[1:]:
        parts = line.split()
        if len(parts) >= 2 and not line.startswith("*"):
            devices.append({"serial": parts[0], "state": parts[1], "detail": line})
    return devices


# v1.1 自动化范围规划：仅用于 DryRun。没有冻结定位器、适配器、流程之前不会发送任何设备输入。
PLANNED_V11_STEPS: tuple[tuple[str, str, tuple[str, ...]], ...] = (
    ("V01", "核对 v1.1 APK 指纹、版本与设备/权限状态", ("AC-01", "AC-02", "AC-34")),
    ("V02", "清数据后的首次启动、四页签与新设置说明", ("AC-01", "AC-29")),
    ("V03", "计划选 T+1，新增开始/结束/期限全空的普通事项", ("AC-04", "AC-08")),
    ("V04", "实现/验证开始、结束与期限可选组合；期限升序、重复拒绝、第10后禁用与服务拒绝", ("AC-05", "AC-07", "AC-09")),
    ("V05", "完成/撤回与首屏‘已过 N 个期限’派生统计；不锁日、不写记录、不发系统通知", ("AC-47", "AC-48", "AC-49")),
    ("V06", "设置全局每日结算 Q=22:00，验证改未来延后与改到已过时刻立即结算", ("AC-13", "AC-17", "AC-18")),
    ("V07", "到 Q 结算/锁定，记录保留全部可选字段/期限/最终状态", ("AC-13", "AC-22", "AC-48")),
    ("V08", "空目标复制保留开始/结束/期限并修改；非空/双击/并发保护", ("AC-36", "AC-37", "AC-39", "AC-40")),
    ("V09", "范围 30→10 与阻挡缩短、数据保留", ("AC-42", "AC-43", "AC-44")),
    ("V10", "提醒时间/开关、权限拒绝与恢复、测试提醒；与 Q/期限独立", ("AC-29", "AC-34")),
    ("V11", "强停冷启/整机重启持久化；核对新字段、期限顺序、Q 与提醒", ("AC-03", "AC-19", "AC-29")),
)


def render_dry_run(book: LocatorBook | None) -> str:
    lines = [
        "日序 v1.1 E2E DryRun（安全模式：不调用 ADB、不清数据、不输入）",
        "v1.0 旧冒烟流程（每日10段定时/最后时段结算等）已废止；以下只是 v1.1 自动化范围规划，尚未实现为可执行流程。",
        "新预期：每天事项不限；单项可选开始/结束/0–10期限；期限只做应用内标记；全局每日结算 Q 默认00:00。",
        "",
    ]
    for sid, title, acs in PLANNED_V11_STEPS:
        lines += [f"{sid}  {title}", f"      关联验收: {', '.join(acs)}"]
    if book is not None:
        lines += [
            "", f"v1.1 真实 UI 定位器: {len(book.keys)} 个，confirmed={len(book.keys) - len(book.unresolved_keys())}；execution_ready={str(book.execution_ready).lower()}；flow_implemented={str(book.flow_implemented).lower()}",
            f"待实现适配器: {'；'.join(book.pending_adapters) if book.pending_adapters else '见 locators.json 说明'}",
            "执行预检阻断项:",
        ] + ["  - " + problem for problem in book.readiness_problems()]
    lines += ["", "v1.1 未执行；旧 v1.0 证据（team/qa/evidence/explore/）仅为历史，不作 v1.1 AC 证据。", "必须先取得 v1.1 候选 APK 与执行授权、抓取新 UI dump 并重做 locators/flow。"]
    return "\n".join(lines)


def selftest_fixture() -> str:
    # 纯合成夹具，仅验证解析/定位算法，不是任何版本的实际界面快照。
    attrs = ('package="example.test" checkable="false" checked="false" clickable="true" enabled="true" scrollable="false" selected="false"')
    return (
        '<?xml version="1.0" encoding="UTF-8"?><hierarchy rotation="0">'
        f'<node index="0" text="保存" resource-id="example.test:id/save" class="android.widget.Button" content-desc="" {attrs} bounds="[0,0][200,100]"/>'
        f'<node index="1" text="事项 A" resource-id="" class="android.widget.TextView" content-desc="期限已过：事项 A" {attrs} bounds="[20,120][220,180]"/>'
        f'<node index="2" text="事项 B" resource-id="" class="android.widget.TextView" content-desc="" {attrs} bounds="[20,200][220,260]"/>'
        '</hierarchy>'
    )


def cmd_self_test() -> int:
    checks = 0

    def check(condition: bool, message: str) -> None:
        nonlocal checks
        if not condition:
            raise AssertionError(message)
        checks += 1

    bounds = Bounds.parse("[20,120][220,180]")
    check(bounds.center == (120, 150), "bounds 中心计算错误")
    for bad in ("", "1,2", "[0,0][0,20]", "[20,10][10,20]"):
        try:
            Bounds.parse(bad)
        except E2EError:
            pass
        else:
            raise AssertionError(f"非法 bounds 未抛错: {bad!r}")
    snapshot = UISnapshot.parse(selftest_fixture())
    check(len(snapshot.elements) == 3, "合成 XML 节点数错误")
    check(len(snapshot.find({"text": "保存", "resource_id_suffix": ":id/save"})) == 1, "文本+资源ID定位失败")
    check(len(snapshot.find({"content_desc_contains": "期限已过"})) == 1, "content-desc 定位失败")
    check(len(snapshot.find({"text_regex": r"^事项 [AB]$"})) == 2, "正则定位失败")
    check(len(snapshot.find({"enabled": True})) == 3, "布尔属性过滤失败")
    try:
        UISnapshot.parse("<not-xml")
    except E2EError:
        pass
    else:
        raise AssertionError("非法 XML 未抛错")
    check(format_literal("{title} / \\d{2}", {"title": "A"}) == "A / \\d{2}", "占位符替换错误")
    try:
        format_literal("{title}/{missing}", {"title": "A"})
    except E2EError:
        pass
    else:
        raise AssertionError("缺模板变量未抛错")
    validate_input_text("QA_20261227")
    for bad in ("", "中文", "with space", "semi;colon", "-lead", "x" * 81):
        try:
            validate_input_text(bad)
        except BlockedError:
            pass
        else:
            raise AssertionError(f"不安全输入被允许: {bad!r}")

    # 合成定位器书：重复匹配报歧义 + index 消歧 + readiness。
    data = {
        "requirement_version": "1.1", "execution_ready": False, "flow_implemented": False,
        "pending_adapters": ["期限编辑适配器"], "package": PACKAGE,
        "locators": {
            "synthetic.duplicate": {"confirmed": True, "candidates": [{"text_regex": r"^事项"}]},
            "synthetic.indexed": {"confirmed": False, "candidates": [{"text_regex": r"^事项", "index": 1}]},
        },
    }
    book = LocatorBook(data, DEFAULT_LOCATORS)
    try:
        book.resolve(snapshot, "synthetic.duplicate")
    except E2EError as exc:
        check("拒绝盲选" in str(exc), "重复匹配未报歧义")
    else:
        raise AssertionError("重复匹配应报歧义但未报")
    check(book.resolve(snapshot, "synthetic.indexed").text == "事项 B", "index 消歧失败")
    problems = book.readiness_problems()
    check(len(problems) >= 4 and any("execution_ready" in p for p in problems), "readiness 未检测未完成契约")
    check(any("flow_implemented" in p for p in problems), "readiness 未检测未实现 v1.1 流程")
    empty = LocatorBook({"requirement_version": "1.1", "locators": {}}, DEFAULT_LOCATORS)
    check(any("locators 为空" in p for p in empty.readiness_problems()), "空定位器未报待冻结")
    plan = render_dry_run(empty)
    for token in ("v1.1", "V04", "AC-47", "AC-48", "AC-49", "v1.0 旧冒烟流程", "未执行"):
        check(token in plan, f"DryRun 缺少 {token}")
    check("不会调用 ADB" not in plan and "不调用 ADB" in plan, "DryRun 安全声明缺失")
    print(f"v1.1 self-test OK：{checks} 项离线检查通过；未调用 ADB、未接触设备或应用数据。")
    return 0


def cmd_doctor(args: argparse.Namespace) -> int:
    try:
        adb_path = resolve_adb(args.adb)
        devices = list_devices(adb_path)
        print(f"ADB: {adb_path}")
        for item in devices or [{"detail": "(无设备)"}]:
            print("  " + item["detail"])
        client = AdbClient(adb_path, args.serial)
        state = client.state()
        print(f"目标设备 {args.serial}: state={state}")
        if state == "device":
            print(f"Android={client.prop('ro.build.version.release')} API={client.prop('ro.build.version.sdk')} locale={client.prop('persist.sys.locale') or client.prop('ro.product.locale')}")
            print(f"boot_completed={client.prop('sys.boot_completed')} device_date={client.device_date()}")
            installed = client.package_installed()
            print(f"包 {PACKAGE} 已安装: {installed}")
            if installed:
                print("包信息: " + json.dumps(client.package_fingerprint(), ensure_ascii=False))
                access = client.shell("run-as", PACKAGE, "pwd", check=False, timeout=15)
                print("run-as 只读通道: " + ("可用" if access.returncode == 0 else "不可用/非 debuggable"))
        else:
            installed = False
        try:
            book = LocatorBook.load(Path(args.locators) if args.locators else DEFAULT_LOCATORS)
            print(f"v1.1 定位契约: {len(book.keys)} 个，confirmed={len(book.keys) - len(book.unresolved_keys())}；execution_ready={book.execution_ready}；flow_implemented={book.flow_implemented}")
            for problem in book.readiness_problems():
                print("  - " + problem)
        except BlockedError as exc:
            print(f"v1.1 定位契约: {exc}")
        print("doctor 只读；v1.1 执行还需新授权、v1.1 APK、重新冻结定位器并实现新流程。")
        return 0 if (state == "device" and client.prop("sys.boot_completed") == "1" and installed) else 2
    except E2EError as exc:
        print(f"BLOCKED：{exc}")
        return 2


def cmd_dump(args: argparse.Namespace) -> int:
    try:
        client = AdbClient(resolve_adb(args.adb), args.serial)
        client.require_online()
        snapshot = client.ui_dump()
        output = Path(args.output).expanduser() if args.output else (DEFAULT_EVIDENCE / "v1.1-ui-dump.xml")
        output.parent.mkdir(parents=True, exist_ok=True)
        output.write_text(snapshot.raw_xml, encoding="utf-8")
        print(f"已保存只读 UI dump：{output.resolve()}；节点数 {len(snapshot.elements)}")
        print(snapshot.brief(args.limit))
        return 0
    except E2EError as exc:
        print(f"BLOCKED：{exc}")
        return 2


def cmd_run(args: argparse.Namespace) -> int:
    try:
        book = LocatorBook.load(Path(args.locators) if args.locators else DEFAULT_LOCATORS)
    except E2EError as exc:
        print(f"BLOCKED：{exc}")
        return 3
    if not args.execute:
        print(render_dry_run(book))
        if args.reset:
            print("\n注意：DryRun 中 --reset 只是标记，实际未清数据。")
        return 0
    # v1.0 流程已废止；v1.1 的 flow_implemented=false 决定下面的预检必拦截。
    problems = book.readiness_problems()
    if not args.reset:
        problems.insert(0, "执行需要显式 --reset（当前 v1.1 流程尚未实现，即使加 --reset 也会被其余前置拦截）")
    if problems:
        print("BLOCKED：v1.1 自动 E2E 尚不可执行；未清数据、未发送任何输入：")
        for problem in problems:
            print("  - " + problem)
        return 3
    print("BLOCKED：v1.1 流程对象尚未实现；本工具不会复用已废止的 v1.0 S01–S14。")
    return 3


def build_parser() -> argparse.ArgumentParser:
    parser = argparse.ArgumentParser(
        prog="rixu_e2e.py",
        description="日序 v1.1 安全 E2E 基础工具。v1.0 旧流程已废止；当前只支持离线自测、只读 doctor/dump 和 DryRun 规划。",
        formatter_class=argparse.RawDescriptionHelpFormatter,
        epilog=(
            "示例：\n  python tests/e2e/rixu_e2e.py --help\n  python tests/e2e/rixu_e2e.py self-test\n"
            "  python tests/e2e/rixu_e2e.py run --dry-run\n  python tests/e2e/rixu_e2e.py doctor --serial emulator-5554\n"
            "  python tests/e2e/rixu_e2e.py dump --output team/qa/evidence/v1.1-ui-dump.xml\n\n"
            "v1.1 新流程/定位器完成后才可评审是否解除 --execute 的安全门。\n不安装 APK、不自动改时间、不写死点击坐标。"
        ),
    )
    sub = parser.add_subparsers(dest="command", metavar="<command>")

    def add_common(p: argparse.ArgumentParser) -> None:
        p.add_argument("--adb", default=None, help="adb 路径；默认 RIXU_ADB/内置路径")
        p.add_argument("--serial", default=os.environ.get("ANDROID_SERIAL", DEFAULT_SERIAL))
        p.add_argument("--locators", default=None, help="v1.1 locators JSON 路径")

    sub.add_parser("self-test", help="离线自测安全辅助层（合成夹具；不调用 ADB）")
    doctor = sub.add_parser("doctor", help="只读检查 adb/设备/包与 v1.1 契约准备度")
    add_common(doctor)
    dump_cmd = sub.add_parser("dump", help="只读抓取当前 UI XML（v1.1 新定位器取证用）")
    add_common(dump_cmd)
    dump_cmd.add_argument("--output", default=None)
    dump_cmd.add_argument("--limit", type=int, default=40)
    run = sub.add_parser("run", help="DryRun v1.1 自动化范围规划；--execute 在流程未实现时会被拦截")
    add_common(run)
    mode = run.add_mutually_exclusive_group()
    mode.add_argument("--dry-run", action="store_true", help="默认：只打印 v1.1 规划与阻断项，不调用 ADB")
    mode.add_argument("--execute", action="store_true", help="当前必被安全门拦截，不会清数据或输入")
    run.add_argument("--reset", action="store_true", help="保留参数用于将来显式清目标包数据；当前不会执行")
    return parser


def main(argv: Sequence[str] | None = None) -> int:
    parser = build_parser()
    args = parser.parse_args(argv)
    if args.command is None:
        parser.print_help()
        return 0
    if args.command == "self-test":
        try:
            return cmd_self_test()
        except (AssertionError, E2EError, OSError, ValueError) as exc:
            print(f"self-test FAILED：{exc}", file=sys.stderr)
            return 1
    if args.command == "doctor":
        return cmd_doctor(args)
    if args.command == "dump":
        return cmd_dump(args)
    if args.command == "run":
        return cmd_run(args)
    parser.print_help()
    return 2


if __name__ == "__main__":
    raise SystemExit(main())
