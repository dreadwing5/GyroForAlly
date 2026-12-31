"""Decky wants Python here. It only starts the C# program and passes words on to it, which does the work."""
import asyncio
import json
import os

import decky

PROGRAM = os.path.join(decky.DECKY_PLUGIN_DIR, "bin", "gyro-for-ally")
# Decky's own libraries must not get into the program.
ENV = {k: v for k, v in os.environ.items() if k != "LD_LIBRARY_PATH"} | {"HOME": decky.DECKY_USER_HOME}


class Plugin:
    one_at_a_time = asyncio.Lock()
    service = None
    is_ending = False
    trouble = ""  # why the service does not run
    look = {}  # how the crosshair looks now; empty is none

    async def _main(self):
        while not self.is_ending:
            last = ""
            try:
                # The service ends when its stdin closes, so it cannot outlive this.
                self.service = await asyncio.create_subprocess_exec(
                    PROGRAM, "serve", "--until-input-ends", env=ENV,
                    stdin=asyncio.subprocess.PIPE, stdout=asyncio.subprocess.PIPE, stderr=asyncio.subprocess.PIPE)
                drawing = asyncio.create_task(self.draw(self.service.stdout))
                async for line in self.service.stderr:
                    last = line.decode().strip()
                    decky.logger.info(last)
                    if last.startswith("listening"):
                        self.trouble = ""
                await self.service.wait()
                await drawing
            except Exception as e:  # whatever it is, the gyro has to come back
                last = str(e)
                decky.logger.error(last)
            self.trouble = last or "The gyro service stopped."
            await asyncio.sleep(2)

    async def draw(self, lines):
        async for line in lines:
            try:
                await self.show(json.loads(line))
            except Exception as e:  # the service must never wait for a reader
                decky.logger.error(f"crosshair: {e!r}")
        self.look = {}
        await decky.emit("crosshair", {})

    async def show(self, look):
        self.look = look
        await decky.emit("crosshair", look)

    async def crosshair(self):
        return self.look

    async def _unload(self):
        self.is_ending = True
        if self.service and self.service.returncode is None:
            self.service.terminate()
            await self.service.wait()

    async def settings(self, words):
        async with self.one_at_a_time:
            try:
                process = await asyncio.create_subprocess_exec(
                    PROGRAM, "settings", *map(str, words), env=ENV,
                    stdout=asyncio.subprocess.PIPE, stderr=asyncio.subprocess.PIPE)
                out, err = await process.communicate()
            except OSError as e:
                return {"error": str(e)}
        if process.returncode:
            return {"error": err.decode().strip()}
        return {"values": json.loads(out), "trouble": self.trouble}
