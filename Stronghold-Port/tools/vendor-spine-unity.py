# tools/vendor-spine-unity.py
#
# 把 spine-unity 3.8 运行时装进 third_party/：UPM 上 `spine-unity/Assets/Spine` 这个 3.8 包**不含** spine-csharp
# 源码（只有一个 "add spine-csharp here.txt" 占位），直接引用会缺 `Spine.AnimationState` 等类型。
# 做法：拷一份 Unity 已拉下来的包（PackageCache），再把 spine-runtimes 3.8 的 `spine-csharp/src/*.cs`
# 填进 `Runtime/spine-csharp/`（包里的 asmdef 正好编译 Runtime/ 下全部源码），最后把 manifest 指向本地目录。
# 源码走 GitHub **blob API**（raw.githubusercontent 在本机网络下会挂起，api.github.com 可用）。
#
# 用法：python tools/vendor-spine-unity.py
# 许可：Spine Runtimes License（随源码一起拷入 third_party/spine-unity-3.8/LICENSE）。
import base64
import json
import shutil
import time
import urllib.request
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
CACHE_GLOB = "com.esotericsoftware.spine.spine-unity@*"
DEST = ROOT / "third_party" / "spine-unity-3.8"
API = "https://api.github.com/repos/EsotericSoftware/spine-runtimes"
TREE = API + "/git/trees/3.8?recursive=1"


def fetch(url: str, tries: int = 5) -> bytes:
    last = None
    for i in range(tries):
        try:
            req = urllib.request.Request(url, headers={"User-Agent": "stronghold-port-vendor"})
            with urllib.request.urlopen(req, timeout=60) as r:
                return r.read()
        except Exception as e:      # 网络抖动：退避重试
            last = e
            time.sleep(1.5 * (i + 1))
    raise last


def blob(sha: str) -> bytes:
    data = json.loads(fetch(API + "/git/blobs/" + sha).decode("utf-8"))
    return base64.b64decode(data["content"])


def main() -> int:
    cache = list((ROOT / "unity/Port/Library/PackageCache").glob(CACHE_GLOB))
    if not cache:
        print("missing PackageCache entry; open the Unity project once with the UPM dependency")
        return 2
    src = cache[0]
    if DEST.exists():
        shutil.rmtree(DEST)
    for f in src.rglob("*"):
        if f.is_dir() or f.suffix == ".meta":
            continue
        out = DEST / f.relative_to(src)
        out.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(f, out)

    tree = json.loads(fetch(TREE).decode("utf-8"))
    entries = {x["path"]: x["sha"] for x in tree["tree"] if x["type"] == "blob"}
    files = [p for p in entries if p.startswith("spine-csharp/src/") and p.endswith(".cs")]
    base = DEST / "Runtime" / "spine-csharp"
    for path in files:
        out = base / path[len("spine-csharp/src/"):]
        out.parent.mkdir(parents=True, exist_ok=True)
        out.write_bytes(blob(entries[path]))
    (DEST / "LICENSE").write_bytes(blob(entries["LICENSE"]))
    print("vendored", len(files), "spine-csharp files ->", DEST)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
