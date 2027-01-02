"""Check pinned GGUF metadata offline, or probe only 32 bytes per file with --online."""
import argparse
import concurrent.futures
import json
from pathlib import Path
import re
import time
from urllib.error import HTTPError, URLError
from urllib.parse import urlsplit
from urllib.request import build_opener, HTTPRedirectHandler, Request

ROOT = Path(__file__).resolve().parents[1]
PART = re.compile(r"(.*)-(\d{5})-of-(\d{5})\.gguf")


def require(ok, message):
    if not ok:
        raise ValueError(message)


def validate(catalog):
    require(isinstance(catalog, list) and catalog, "Missing catalog")
    for field in ("key", "name", "id"):
        unique = {m[field].strip().casefold() for m in catalog}
        require("" not in unique and len(unique) == len(catalog), f"Empty or duplicate {field}")
    digests = set()
    for model in catalog:
        key, repo = model["key"], model["id"]
        require(re.fullmatch(r"[a-zA-Z0-9][a-zA-Z0-9._+-]{0,119}", key), f"Invalid key {key}")
        require(re.fullmatch(r"[a-zA-Z0-9_-]+/[a-zA-Z0-9][a-zA-Z0-9._+-]+", repo), f"Invalid repository for {key}")
        require(re.fullmatch(r"[0-9a-f]{40}", model["sha"]), f"Unpinned revision for {key}")
        require(re.fullmatch(r"[a-zA-Z0-9._+-]{1,100}", model["license"]), f"Missing license for {key}")
        parts = model["files"]
        require(isinstance(parts, list) and parts, f"No weights for {key}")
        stem = None
        for index, file in enumerate(parts, 1):
            name = file["rfilename"]
            require(re.fullmatch(r"(?:[a-zA-Z0-9_-]+/)?[a-zA-Z0-9][a-zA-Z0-9._+-]*\.gguf", name), f"Invalid path for {key}")
            require(type(file["size"]) is int and file["size"] > 32, f"Bad size for {key}")
            digest = file["digest"]
            require(re.fullmatch(r"[0-9a-f]{64}", digest) and digest not in digests, f"Missing or duplicate hash for {key}")
            digests.add(digest)
            part = PART.fullmatch(name)
            if part or len(parts) != 1:
                require(part and (int(part[2]), int(part[3])) == (index, len(parts)), f"Invalid shard sequence for {key}")
                stem = stem or part[1]
                require(stem == part[1], f"Inconsistent shard name for {key}")
    return len(digests)


class HuggingFaceRedirect(HTTPRedirectHandler):
    def redirect_request(self, req, fp, code, msg, headers, newurl):
        url = urlsplit(newurl)
        host = url.hostname or ""
        if url.scheme != "https" or not (host == "huggingface.co" or host.endswith((".hf.co", ".huggingface.co"))):
            raise ValueError("Unexpected destination")
        return super().redirect_request(req, fp, code, msg, headers, newurl)


def probe(work):
    model, file = work
    url = f'https://huggingface.co/{model["id"]}/resolve/{model["sha"]}/{file["rfilename"]}'
    request = Request(url, headers={"Range": "bytes=0-31", "User-Agent": "Atleyra-Catalog"})
    for attempt in range(3):
        try:
            with build_opener(HuggingFaceRedirect()).open(request, timeout=30) as response:
                if response.status == 206:
                    require(response.headers.get("Content-Range") == f'bytes 0-31/{file["size"]}', "Incorrect range or total size")
                else:
                    require(response.status == 200 and int(response.headers.get("Content-Length", 0)) == file["size"], "Incorrect total size")
                data = response.read(32)
                require(len(data) == 32 and data.startswith(b"GGUF"), "Invalid GGUF header")
                return None
        except (URLError, OSError, ValueError) as error:
            reason = f"HTTP {error.code}" if isinstance(error, HTTPError) else (
                str(error) if isinstance(error, ValueError) else type(error).__name__)
            if attempt < 2:
                time.sleep(1.5 * (attempt + 1))
    # Do not log signed redirect URLs.
    return f'{model["key"]} · {file["rfilename"]} · {reason}'


def vision_file(catalog):
    spec = json.loads((ROOT / "models/vision.json").read_text("utf-8-sig"))
    require(spec["model"] == "Qwen3.5-4B", "Unsupported vision base model")
    base = next((model for model in catalog if model["key"] == spec["model"]), None)
    require(base and spec["repository"] == base["id"] and spec["revision"] == base["sha"] and
            spec["license"] == base["license"], "Mismatched vision weights")
    require(spec["filename"] == "mmproj-F16.gguf" and spec["size"] == 672423616 and
            spec["digest"] == "cd88edcf8d031894960bb0c9c5b9b7e1fea6ebee02b9f7ce925a00d12891f864",
            "Unreviewed Qwen 3.5 vision component")
    return base, {"rfilename": spec["filename"], "size": spec["size"], "digest": spec["digest"]}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--online", action="store_true", help="Verify public GGUF headers and lengths on Hugging Face")
    args = parser.parse_args()
    catalog = json.loads((ROOT / "models/catalog.json").read_text("utf-8-sig"))
    picture = vision_file(catalog)
    print(f"{len(catalog)} models, {validate(catalog)} files. Revisions and shard lists OK.")
    if args.online:
        work = [(model, file) for model in catalog for file in model["files"]]
        work.append(picture)
        with concurrent.futures.ThreadPoolExecutor(4) as pool:
            failures = [result for result in pool.map(probe, work) if result]
        if failures:
            raise SystemExit("\n".join(failures))
        print(f"GGUF headers and file sizes verified for {len(work)} files. No full downloads.")


if __name__ == "__main__":
    main()
