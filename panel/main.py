"""Decky wants Python here. It only passes words on to the C# program, which does the work."""
import asyncio
import json
import os

import decky

PROGRAM = os.path.join(decky.DECKY_USER_HOME, ".local/bin/gyro-for-ally")


class Plugin:
    one_at_a_time = asyncio.Lock()

    async def settings(self, words):
        # Decky's own libraries must not get into the program.
        env = {k: v for k, v in os.environ.items() if k != "LD_LIBRARY_PATH"} | {"HOME": decky.DECKY_USER_HOME}
        async with self.one_at_a_time:
            try:
                process = await asyncio.create_subprocess_exec(
                    PROGRAM, "settings", *map(str, words), env=env,
                    stdout=asyncio.subprocess.PIPE, stderr=asyncio.subprocess.PIPE)
                out, err = await process.communicate()
            except OSError as e:
                return {"error": str(e)}
        return {"error": err.decode().strip()} if process.returncode else {"values": json.loads(out)}
