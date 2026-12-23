"""Connect to a packaged editor and print its identity and tools without editing or launching the UI."""
import argparse
import asyncio
import json
from pathlib import Path


async def inspect(root, project):
    server = root / "tools/mcp/DeepEditor.McpServer.exe"
    proc = await asyncio.create_subprocess_exec(
        str(server), "--root", str(root), cwd=root, stdin=asyncio.subprocess.PIPE,
        stdout=asyncio.subprocess.PIPE, limit=16 * 1024 * 1024)

    async def send(message):
        message["jsonrpc"] = "2.0"
        proc.stdin.write(json.dumps(message).encode() + b"\n")
        await proc.stdin.drain()

    async def request(number, method, params):
        await send({"id": number, "method": method, "params": params})
        while True:
            line = await proc.stdout.readline()
            if not line:
                raise RuntimeError(f"Server closed stdout during {method}. Check stderr and the package.")
            reply = json.loads(line)
            if "id" not in reply:
                continue
            if reply.get("method") == "ping":
                await send({"id": reply["id"], "result": {}})
                continue
            if reply["id"] != number or "result" not in reply:
                raise RuntimeError(f"{method} failed: {reply}")
            return reply["result"]

    try:
        hello = await request(1, "initialize", {
            "protocolVersion": "2025-11-25", "capabilities": {},
            "clientInfo": {"name": "inspect-editor", "version": "1.0"}})
        if hello["protocolVersion"] not in ("2025-11-25", "2025-06-18") or "tools" not in hello["capabilities"]:
            raise RuntimeError(f"Unsupported server capabilities: {hello}")
        await send({"method": "notifications/initialized"})
        number, params, tools = 2, {}, {}
        while True:
            page = await request(number, "tools/list", params)
            number += 1
            for tool in page["tools"]:
                if tool["name"] in tools:
                    raise RuntimeError(f"Duplicate tool name: {tool['name']}")
                tools[tool["name"]] = tool
            if not page.get("nextCursor"):
                break
            params = {"cursor": page["nextCursor"]}
        if "editor.describe" not in tools:
            raise RuntimeError("This server does not advertise editor.describe.")
        response = await request(number, "tools/call", {"name": "editor.describe", "arguments": {}})
        receipt = response.get("structuredContent") or {}
        if response.get("isError") or receipt.get("status") != "succeeded":
            raise RuntimeError(f"editor.describe failed: {response}")
        identity = receipt["result"]
        if (Path(identity["editorRoot"]).resolve() != root or
                Path(identity["dataRoot"]).resolve() != root / "data" or
                (project and identity["projectId"] != project)):
            raise RuntimeError(f"Unexpected editor identity: {identity}")
        return {"server": hello["serverInfo"], "editor": identity,
                "toolCount": len(tools), "tools": sorted(tools)}
    finally:
        proc.stdin.close()
        try:
            await asyncio.wait_for(proc.wait(), 5)
        except asyncio.TimeoutError:
            proc.kill()
            await proc.wait()


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--root", type=Path, required=True, help="GameEditor directory containing tools and data")
    parser.add_argument("--project", help="Expected projectId")
    args = parser.parse_args()
    try:
        result = asyncio.run(asyncio.wait_for(inspect(args.root.resolve(strict=True), args.project), 90))
    except asyncio.TimeoutError:
        raise SystemExit("Timeout waiting for MCP. Check the worker, desktop catalog and project root.")
    except (KeyError, OSError, RuntimeError, ValueError) as error:
        raise SystemExit(f"Editor probe failed: {error}")
    print(json.dumps(result, ensure_ascii=False, indent=2))
