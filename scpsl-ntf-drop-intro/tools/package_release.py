"""Pack a built plugin and the editable project. Keep local dependencies and previews separate."""

from hashlib import sha256
from pathlib import Path
from tempfile import TemporaryDirectory
from zipfile import ZIP_DEFLATED, ZipFile, ZipInfo

ROOT = Path(__file__).resolve().parents[1]
DEST = ROOT / "release"
PREFIX = "NtfDropIntro-3.0.0"


def archive(suffix, payload):
    output = DEST / f"{PREFIX}-{suffix}.zip"
    # Check an archive before it can replace an earlier release.
    with TemporaryDirectory(dir=DEST) as work:
        temp = Path(work) / output.name
        with ZipFile(temp, "w") as z:
            for name, data in sorted(payload.items()):
                entry = ZipInfo(name, date_time=(2026, 12, 19, 0, 0, 0))
                entry.external_attr = 0o100644 << 16
                z.writestr(entry, data, compress_type=ZIP_DEFLATED, compresslevel=9)
        with ZipFile(temp) as z:
            if z.testzip() or sorted(z.namelist()) != sorted(payload):
                raise ValueError(f"Bad archive {temp.name}")
            for name, expected in payload.items():
                if z.read(name) != expected:
                    raise ValueError(f"Bad file {name} in {temp.name}")
        temp.replace(output)
    print(f"{output.name}: {len(payload)} files, {output.stat().st_size:,} bytes")
    return output


def main():
    DEST.mkdir(exist_ok=True)
    dll = ROOT / "bin" / "NtfDropIntro.dll"
    binary = dll.read_bytes()
    doc = (ROOT / "README.md").read_bytes()
    digest = sha256(binary).hexdigest()
    notes = f"""九尾狐增援入场 3.0.0 ｜ 测试服离线兼容构建

目标为 SCP:SL 15.0 与 LabAPI 2.0。尚未在真实 15.0 服务器联机测试。
当前编译引用为 Northwood.LabAPI 2.0.0-beta.1。不要将此插件安装在 LabAPI 1.x 的服务器上。

先停止测试实例，把旧插件备份到加载目录以外。只将 NtfDropIntro.dll 放入
对应的 LabAPI/plugins/<端口>/，确保共享目录没有另一份同名插件。
启动实例后，使用有 PlayersManagement 权限的存活人类角色在客户端控制台输入
.ntf compact 或 .ntf full 预览。默认完整版。个人输入 .ntf skip 可立即退出。
管理员可用 .ntf mode compact 切换后续自动入场版本。
较宽视场可用 .ntf lens wide 调整下一次入场，.ntf lens standard 恢复默认机位。
测试包内嵌参考片原声。公开使用前请确认音轨授权。

回滚时停止测试实例，移出本 DLL 并恢复备份。详细验收步骤见 README.md。

NtfDropIntro.dll SHA-256
{digest}
"""
    deploy = archive("test", {dll.name: binary, "README.md": doc, "安装与回滚.txt": notes.encode("utf-8-sig")})
    items = [
        "README.md",
        "requirements.txt",
        "build.ps1",
        "preview/ExportHud.cs",
        "assets/NtfDrop.stage",
        "assets/NtfDrop.pcm",
        "assets/NtfDrop_Source.wav",
    ]
    for pattern in (
        "src/*.cs",
        "tools/*.glsl",
        "tools/*.html",
        "tools/*.py",
        "tests/*.cs",
        "tests/*.ps1",
        "tests/*.py",
    ):
        items += [f.relative_to(ROOT).as_posix() for f in ROOT.glob(pattern) if f.is_file()]
    source = archive("source", {"NtfDropIntro/" + s: (ROOT / s).read_bytes() for s in items})
    checks = []
    for file in (
        deploy,
        source,
        dll,
        ROOT / "preview/NtfDrop_Approach.mp4",
        ROOT / "preview/NtfDrop_Impact_4K.mp4",
        ROOT / "preview/NtfDrop_Preview.mp4",
        ROOT / "preview/NtfDrop_Compact.mp4",
        ROOT / "preview/NtfDrop_Cinema_4K.mp4",
        ROOT / "preview/NtfDrop_Stage.mp4",
        ROOT / "preview/NtfDrop_Wide.mp4",
        ROOT / "preview/NtfDrop_Compare.html",
    ):
        if file.is_file():
            rel = file.name if file.parent == DEST else "../" + file.relative_to(ROOT).as_posix()
            checks.append(f"{sha256(file.read_bytes()).hexdigest()}  {rel}\n")
    (DEST / "SHA256SUMS.txt").write_text("".join(checks), encoding="ascii", newline="\n")


if __name__ == "__main__":
    main()
