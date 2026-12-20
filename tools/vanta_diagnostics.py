"""Local CLI and stdio MCP server for a Vanta instance started with --diagnostics."""

import argparse
import base64
import errno
import json
import os
from pathlib import Path
import sys
import time


PIPE_ROOT = "\\\\.\\pipe\\"
PIPE_PREFIX = "vanta-diagnostics-"
VECTOR = {"type": "array", "items": {"type": "number"}, "minItems": 3, "maxItems": 3}
VIEWPORT_POINT = {"type": "array", "items": {"type": "number", "minimum": 0, "maximum": 1},
                  "minItems": 2, "maxItems": 2}
EDIT_ACTIONS = ["status", "search", "new", "open", "save", "select", "add", "duplicate", "copy", "cut", "paste", "delete",
                "move", "rotate", "scale", "undo", "redo", "export_sixm_scene",
                "interior_previews", "set_interior_preview",
                "physics_preview_start", "physics_preview_stop", "physics_preview_status",
                "cloth_preview_show", "curtain_preview_show", "cloth_preview_clear"]
TOOLS = [
    ("camera", "Read the Vanta camera pose in world coordinates and radians.", {}, []),
    ("set_camera", "Move the Vanta perspective editor camera to a reproducible pose.",
     {"position": VECTOR, "rotation": VECTOR}, ["position", "rotation"]),
    ("inspect_lod", "Inspect the latest streaming selection around the camera. Filter by model name or ID.",
     {"filter": {"type": "string", "maxLength": 120}}, []),
    ("capture", "Capture the Vanta DirectX viewport as a PNG.", {}, []),
    ("frame_stats", "Measure render time and edited objects drawn in one frame.",
     {"include_gpu": {"type": "boolean", "description": "Request an asynchronous GPU timestamp sample."}}, []),
    ("pick", "Find the selectable scene mesh under a normalized viewport point (top-left origin).",
     {"point": VIEWPORT_POINT}, ["point"]),
    ("collision_ray", "Raycast against the active level's physics. Static geometry only by default.",
     {"position": VECTOR, "direction": VECTOR,
      "max_distance": {"type": "number", "exclusiveMinimum": 0, "maximum": 1000},
      "include_dynamic": {"type": "boolean"}}, ["position", "direction"]),
    ("set_render_options", "Temporarily override Vanta lighting options or inspect a deferred render buffer.",
     {"ssr": {"type": "boolean"}, "refraction_blur": {"type": "boolean"}, "environment_map": {"type": "boolean"},
      "ocean": {"type": "boolean"}, "freeze_refraction": {"type": "boolean"},
      "ssao": {"type": "boolean"}, "occlusion": {"type": "boolean"},
      "environment_component": {"type": "string", "enum": ["all", "diffuse", "specular"]},
      "debug_buffer": {"type": "string", "enum": ["", "albedo", "normals", "specular", "irradiance", "depth", "ssao", "ssr"]},
      "debug_sample": {"type": "integer", "minimum": 0, "maximum": 7},
      "refresh_environment_map": {"type": "boolean"}}, []),
    ("set_hidden_placements", "Temporarily hide exact streaming placement keys for comparison. An empty list restores the scene.",
     {"keys": {"type": "array", "items": {"type": "string", "maxLength": 120}, "maxItems": 64}}, ["keys"]),
    ("edit_map", "Run a Vanta map editor action using the live editor selection. Files use .vanta-map.json.",
     {"action": {"type": "string", "enum": EDIT_ACTIONS}, "path": {"type": "string"},
      "steps": {"type": "integer", "minimum": 0, "maximum": 600},
      "show_surface": {"type": "boolean"}, "cloth_contact": {"type": "boolean"}, "cloth_surface_contact": {"type": "boolean"},
      "cloth_convex_contact": {"type": "boolean"}, "cloth_authored_mass": {"type": "boolean"},
      "model": {"type": "string"}, "filter": {"type": "string", "maxLength": 120},
      "world_id": {"type": "string"}, "package_version": {"type": "string"},
      "interior_id": {"type": "integer", "minimum": 0}, "entity_set": {"type": "string"},
      "entity_sets": {"type": "array", "items": {"type": "string"}},
      "add_to_selection": {"type": "boolean"},
      "point": VIEWPORT_POINT, "position": VECTOR, "scale": VECTOR,
      "orientation": {"type": "array", "items": {"type": "number"}, "minItems": 4, "maxItems": 4}}, ["action"]),
]
TOOL_SCHEMA = [
    {"name": name, "description": description, "inputSchema": {
        "type": "object", "properties": properties, "required": required, "additionalProperties": False,
    }}
    for name, description, properties, required in TOOLS
]
SCHEMA_BY_NAME = {tool["name"]: tool["inputSchema"] for tool in TOOL_SCHEMA}


def call_vanta(command, arguments, pid=None):
    schema = SCHEMA_BY_NAME[command]
    if not isinstance(arguments, dict) or arguments.keys() - schema["properties"].keys():
        raise ValueError(f"Unexpected arguments for {command}.")
    if set(schema["required"]) - arguments.keys():
        raise ValueError(f"Missing required arguments for {command}.")
    if pid is None:
        pipes = [name for name in os.listdir(PIPE_ROOT) if name.startswith(PIPE_PREFIX)]
        if len(pipes) != 1:
            raise ValueError("Start Vanta with --diagnostics or specify the PID of a diagnostics instance.")
        pipe_name = pipes[0]
    else:
        pipe_name = f"{PIPE_PREFIX}{int(pid)}"

    request = {"Command": command}
    request.update({key.title().replace("_", ""): value for key, value in arguments.items() if value is not None})
    payload = (json.dumps(request, allow_nan=False) + "\n").encode()
    # Vanta closes and recreates the pipe after each response.
    for attempt in range(10):
        try:
            fd = os.open(PIPE_ROOT + pipe_name, os.O_RDWR | os.O_BINARY)
            break
        except OSError as error:
            if attempt == 9 or error.errno not in (errno.EINVAL, errno.ENOENT, errno.EBUSY):
                raise
            time.sleep(0.1)
    with os.fdopen(fd, "rb") as pipe:
        os.write(fd, payload)
        line = pipe.readline()
    if not line:
        raise RuntimeError("Vanta closed the diagnostics connection without responding.")
    response = json.loads(line)
    if "Error" in response:
        raise RuntimeError(response["Error"])
    return response["Result"]


def serve_mcp(pid):
    for line in sys.stdin:
        try:
            message = json.loads(line)
        except json.JSONDecodeError:
            print(json.dumps({"jsonrpc": "2.0", "id": None, "error": {"code": -32700, "message": "Parse error"}}),
                  flush=True)
            continue
        if not isinstance(message, dict) or "id" not in message:
            continue
        response = {"jsonrpc": "2.0", "id": message["id"]}
        method = message.get("method")
        params = message.get("params") or {}
        if method == "initialize":
            version = params.get("protocolVersion")
            response["result"] = {
                "protocolVersion": version if version in ("2024-11-05", "2025-03-26", "2025-06-18") else "2025-11-25",
                "capabilities": {"tools": {}},
                "serverInfo": {"name": "vanta-diagnostics", "version": "1.0.0"},
            }
        elif method == "ping":
            response["result"] = {}
        elif method == "tools/list":
            response["result"] = {"tools": TOOL_SCHEMA}
        elif method == "tools/call":
            name = params.get("name")
            if not isinstance(name, str) or name not in SCHEMA_BY_NAME:
                response["error"] = {"code": -32602, "message": "Unknown tool"}
            else:
                try:
                    result = call_vanta(name, params.get("arguments") or {}, pid)
                    if name == "capture":
                        content = [{"type": "image", "mimeType": "image/png", "data": result["Png"]}]
                    else:
                        content = [{"type": "text", "text": json.dumps(result, ensure_ascii=False)}]
                    response["result"] = {"content": content}
                except (OSError, ValueError, RuntimeError) as error:
                    response["result"] = {"isError": True, "content": [{"type": "text", "text": str(error)}]}
        else:
            response["error"] = {"code": -32601, "message": "Method not found"}
        print(json.dumps(response), flush=True)


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--pid", type=int, default=os.getenv("VANTA_DIAGNOSTICS_PID"))
    subparsers = parser.add_subparsers(dest="command")
    subparsers.add_parser("camera")
    move = subparsers.add_parser("set_camera")
    move.add_argument("--position", nargs=3, required=True, type=float)
    move.add_argument("--rotation", nargs=3, required=True, type=float)
    inspect = subparsers.add_parser("inspect_lod")
    inspect.add_argument("--filter")
    frame_stats = subparsers.add_parser("frame_stats")
    frame_stats.add_argument("--include-gpu", action="store_true", default=None)
    capture = subparsers.add_parser("capture")
    capture.add_argument("output", type=Path)
    pick = subparsers.add_parser("pick")
    pick.add_argument("point", nargs=2, type=float)
    collision = subparsers.add_parser("collision_ray")
    collision.add_argument("--position", nargs=3, required=True, type=float)
    collision.add_argument("--direction", nargs=3, required=True, type=float)
    collision.add_argument("--max-distance", type=float)
    collision.add_argument("--include-dynamic", action="store_true", default=None)
    render = subparsers.add_parser("set_render_options")
    render.add_argument("--ssr", action=argparse.BooleanOptionalAction)
    render.add_argument("--refraction-blur", action=argparse.BooleanOptionalAction)
    render.add_argument("--ocean", action=argparse.BooleanOptionalAction)
    render.add_argument("--freeze-refraction", action="store_true", default=None)
    render.add_argument("--environment-map", action=argparse.BooleanOptionalAction)
    render.add_argument("--ssao", action=argparse.BooleanOptionalAction)
    render.add_argument("--occlusion", action=argparse.BooleanOptionalAction)
    render.add_argument("--environment-component", choices=["all", "diffuse", "specular"])
    render.add_argument("--debug-buffer", choices=["", "albedo", "normals", "specular", "irradiance", "depth", "ssao", "ssr"])
    render.add_argument("--debug-sample", type=int, choices=range(8))
    render.add_argument("--refresh-environment-map", action="store_true")
    hide = subparsers.add_parser("set_hidden_placements")
    hide.add_argument("keys", nargs="*")
    edit = subparsers.add_parser("edit_map")
    edit.add_argument("action", choices=EDIT_ACTIONS)
    edit.add_argument("--path")
    edit.add_argument("--model")
    edit.add_argument("--steps", type=int)
    edit.add_argument("--show-surface", action="store_true", default=None)
    edit.add_argument("--filter")
    edit.add_argument("--world-id")
    edit.add_argument("--package-version")
    edit.add_argument("--interior-id", type=int)
    groups = edit.add_mutually_exclusive_group()
    groups.add_argument("--entity-set", help="Optional group hash, or omit to restore the session default.")
    groups.add_argument("--entity-sets", nargs="+", help="Choose several optional groups together.")
    groups.add_argument("--base-only", dest="entity_set", action="store_const", const="",
                      help="Show only the base entities of the selected interior.")
    edit.add_argument("--add-to-selection", action="store_true", default=None)
    edit.add_argument("--point", nargs=2, type=float)
    edit.add_argument("--position", nargs=3, type=float)
    edit.add_argument("--orientation", nargs=4, type=float)
    edit.add_argument("--scale", nargs=3, type=float)
    args = parser.parse_args()
    if args.command is None:
        serve_mcp(args.pid)
        return

    arguments = {}
    for key in SCHEMA_BY_NAME[args.command]["properties"]:
        value = getattr(args, key)
        if value is not None:
            arguments[key] = value
    try:
        result = call_vanta(args.command, arguments, args.pid)
        if args.command == "capture":
            args.output.write_bytes(base64.b64decode(result.pop("Png")))
            result["Path"] = str(args.output.resolve())
        print(json.dumps(result, indent=2))
    except (OSError, ValueError, RuntimeError) as error:
        parser.exit(1, f"{error}\n")


if __name__ == "__main__":
    main()
