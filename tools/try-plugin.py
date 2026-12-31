"""Starts the built plugin as Decky does, with a pretend service, and checks that it starts, passes the crosshair on and ends."""
import asyncio
import logging
import os
import sys
import tempfile
import types

folder = os.path.abspath(sys.argv[1])
told = []
decky = types.ModuleType("decky")
decky.logger = logging.getLogger()
decky.DECKY_USER_HOME = tempfile.mkdtemp()


async def emit(event, *values):
    told.append((event, *values))


decky.emit = emit
sys.modules["decky"] = decky


async def attempt(program):
    decky.DECKY_PLUGIN_DIR = program
    names = {"__name__": "_"}
    with open(os.path.join(folder, "main.py")) as f:
        exec(compile(f.read(), "main.py", "exec"), names)
    plugin = names["Plugin"]()
    main = asyncio.create_task(plugin._main())
    await asyncio.sleep(1)
    result = plugin.trouble, await plugin.crosshair(), await plugin.settings([])
    await plugin._unload()
    main.cancel()
    return result


async def check():
    trouble, _, answer = await attempt(folder)
    assert trouble in ("", "GyroForAlly already runs"), trouble
    assert answer["values"]["supported"], answer

    pretend = tempfile.mkdtemp()
    os.mkdir(os.path.join(pretend, "bin"))
    path = os.path.join(pretend, "bin", "gyro-for-ally")
    with open(path, "w") as f:
        f.write('#!/bin/sh\n[ "$1" = settings ] && echo "{}" && exit\necho listening >&2\necho nonsense\necho \'{"Crosshair.Shape":"Dot"}\'\nexec cat\n')
    os.chmod(path, 0o755)
    told.clear()
    _, look, _ = await attempt(pretend)
    assert look == {"Crosshair.Shape": "Dot"}, look
    assert told[0] == ("crosshair", look), told


asyncio.run(check())
print("the plugin starts")
