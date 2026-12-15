#!/usr/bin/env python3
"""Split the WebGL data file into parts the host accepts, and make index.html join them.

Cloudflare Workers static assets refuse files over 25 MiB, and Builds/Web/Build/Web.data.unityweb (Brotli) is
about that size. This cuts it into parts of PART_BYTES, deletes the original, and patches index.html so the page
downloads the parts, joins them into one Blob and hands its URL to Unity as dataUrl. A gzip build (RemoteRunner)
is unpacked by the browser's own DecompressionStream before Unity sees it: Unity's JavaScript decompression
fallback sometimes failed on the ~26 MB data file ("reading 'subarray'"). Browsers without DecompressionStream
get the packed Blob and Unity's fallback unpacks it as before.

Run after RemoteRunner.BuildWebGL (tools/deploy-web.sh does). Safe to run twice: an already split build is left alone.
Usage: python3 -I tools/split-web-data.py [Builds/Web]
"""
import hashlib
import json
import os
import re
import sys

PART_BYTES = 20 * 1024 * 1024  # under the 25 MiB per-file limit, with room for the file to grow
DATA = "Web.data.unityweb"
MARKER = "/* LD split data */"

ORIGINAL_DATA_URL = 'dataUrl: buildUrl + "/Web.data.unityweb",'
ORIGINAL_ONLOAD = "script.onload = () => {"
ORIGINAL_SCRIPT = '      var script = document.createElement("script");'
ORIGINAL_CREATE = "        createUnityInstance(canvas, config, (progress) => {"

JOIN_JS = """      __MARKER__
      // The data file is split in parts (tools/split-web-data.py: the host limits files to 25 MiB). Download them,
      // join them into one Blob and give Unity its URL. Same bytes as one file; Unity unpacks them as before.
      var ldDataParts = __PARTS__;
      var ldDataBytes = __BYTES__;
      var ldDataGzip = __GZIP__;
      async function ldJoinData(onProgress) {
        var blobs = [], loaded = 0;
        for (var i = 0; i < ldDataParts.length; i++) {
          // A slow or dropped connection (e.g. the CDN's first fetch of a new build) is retried twice.
          for (var attempt = 1; ; attempt++) {
            var chunks = [], got = 0;
            try {
              var res = await fetch(buildUrl + "/" + ldDataParts[i]);
              if (!res.ok) throw new Error("Could not download " + ldDataParts[i] + " (" + res.status + ")");
              var reader = res.body.getReader();
              for (;;) {
                var step = await reader.read();
                if (step.done) break;
                chunks.push(step.value);
                got += step.value.length;
                onProgress(Math.min(1, (loaded + got) / ldDataBytes));
              }
              break;
            } catch (e) {
              if (attempt >= 3) throw e;
              console.log("[LD] Retrying " + ldDataParts[i] + " after: " + e.message);
              await new Promise(function (r) { setTimeout(r, 1500 * attempt); });
            }
          }
          for (var c = 0; c < chunks.length; c++) blobs.push(chunks[c]);
          loaded += got;
        }
        var packed = new Blob(blobs, { type: "application/octet-stream" });
        if (ldDataGzip && typeof DecompressionStream === "function") {
          // Native unpacking: fast and light, and Unity then reads the data as it is.
          var unpacked = await new Response(packed.stream().pipeThrough(new DecompressionStream("gzip"))).blob();
          return URL.createObjectURL(unpacked);
        }
        return URL.createObjectURL(packed);
      }
"""

JOIN_CALL = """        loadingContainer.style.display = "block";
        try {
          config.dataUrl = await ldJoinData((p) => { progressBarFull.style.width = 100 * p + "%"; });
        } catch (e) {
          alert("Loading the game failed: " + e.message + ". Please reload the page.");
          return;
        }
        progressBarFull.style.width = "0%";
"""


def stamp(web):
    """Add ?v=<content hash> to every build file URL in index.html (loader, framework, code, data parts).

    The host lets browsers keep old copies until they revalidate; a page that mixes files of two builds fails
    (e.g. an old loader with new code). Versioned URLs make each page load one consistent build.
    """
    build = os.path.join(web, "Build")
    index = os.path.join(web, "index.html")
    html = open(index, encoding="utf-8").read()
    for name in sorted(os.listdir(build)):
        if not (name.endswith(".js") or name.endswith(".unityweb") or name.startswith("Web.data.part")):
            continue
        digest = hashlib.sha1(open(os.path.join(build, name), "rb").read()).hexdigest()[:10]
        # "/Web.loader.js" + optional old ?v=..., or "Web.data.part1.bin" inside the parts list
        html, n = re.subn(re.escape(name) + r'(\?v=[0-9a-f]+)?(?=")', f"{name}?v={digest}", html)
        if n == 0 and not name.endswith(DATA):
            print(f"split-web-data: {name} is not referenced by index.html", file=sys.stderr)
    with open(index, "w", encoding="utf-8") as f:
        f.write(html)
    print("split-web-data: file URLs stamped with content hashes")


def refresh_join(index, html):
    """Replace an already patched join block with this script's current one (same parts, size and format)."""
    start = html.index("      " + MARKER)
    end = html.index(ORIGINAL_SCRIPT, start)
    block = html[start:end]
    parts = re.sub(r"\?v=[0-9a-f]+", "", re.search(r"var ldDataParts = (\[.*?\]);", block).group(1))
    size = re.search(r"var ldDataBytes = (\d+);", block).group(1)
    gz = re.search(r"var ldDataGzip = (true|false);", block).group(1)
    join_js = (JOIN_JS.replace("__MARKER__", MARKER).replace("__PARTS__", parts)
               .replace("__BYTES__", size).replace("__GZIP__", gz))
    with open(index, "w", encoding="utf-8") as f:
        f.write(html[:start] + join_js + "\n" + html[end:])


def main():
    web = sys.argv[1] if len(sys.argv) > 1 else "Builds/Web"
    build = os.path.join(web, "Build")
    data = os.path.join(build, DATA)
    index = os.path.join(web, "index.html")

    if not os.path.exists(data):
        html = open(index, encoding="utf-8").read()
        if MARKER in html:
            print("split-web-data: already split")
            refresh_join(index, html)
            stamp(web)
            return 0
        print(f"split-web-data: {data} is missing and index.html is not patched", file=sys.stderr)
        return 1

    for name in os.listdir(build):
        if name.startswith("Web.data.part"):
            os.remove(os.path.join(build, name))

    size = os.path.getsize(data)
    parts = []
    with open(data, "rb") as src:
        while True:
            chunk = src.read(PART_BYTES)
            if not chunk:
                break
            name = f"Web.data.part{len(parts) + 1}.bin"
            with open(os.path.join(build, name), "wb") as dst:
                dst.write(chunk)
            parts.append(name)

    html = open(index, encoding="utf-8").read()
    for needle in (ORIGINAL_DATA_URL, ORIGINAL_ONLOAD, ORIGINAL_CREATE, ORIGINAL_SCRIPT):
        if html.count(needle) != 1:
            print(f"split-web-data: index.html changed shape, cannot find: {needle}", file=sys.stderr)
            for name in parts:
                os.remove(os.path.join(build, name))
            return 1
    with open(data, "rb") as src:
        gzip_data = src.read(2) == b"\x1f\x8b"
    join_js = (JOIN_JS.replace("__MARKER__", MARKER).replace("__PARTS__", json.dumps(parts))
               .replace("__BYTES__", str(size)).replace("__GZIP__", "true" if gzip_data else "false"))
    html = html.replace(ORIGINAL_DATA_URL, 'dataUrl: "", // set from the joined parts, see ldJoinData')
    html = html.replace(ORIGINAL_SCRIPT, join_js + "\n" + ORIGINAL_SCRIPT, 1)
    html = html.replace(ORIGINAL_ONLOAD, "script.onload = async () => {")
    html = html.replace(ORIGINAL_CREATE, JOIN_CALL + ORIGINAL_CREATE)
    with open(index, "w", encoding="utf-8") as f:
        f.write(html)

    os.remove(data)
    print(f"split-web-data: {size} bytes -> {len(parts)} parts: {', '.join(parts)}")
    stamp(web)
    return 0


if __name__ == "__main__":
    sys.exit(main())
