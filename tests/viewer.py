"""End-to-end test using only the loopback pattern source. Requires Chromium and Playwright."""
import os
import queue
import re
import socket
import subprocess
import threading

from playwright.sync_api import sync_playwright

with socket.socket() as sock:
    sock.bind(('127.0.0.1', 0))
    port = sock.getsockname()[1]
url = f'https://127.0.0.1:{port}'
pins = queue.Queue()


def read_host():
    for line in host.stdout:
        match = re.search(r'PIN (\d{12})', line)
        if match:
            pins.put(match[1])
        elif 'SHA256' not in line:
            print(line.strip())


host = subprocess.Popen(['dotnet', 'windows/bin/Debug/net10.0/ExtendScreen.Host.dll',
                         'screen', '127.0.0.1', '0', str(port)],
                        stdout=subprocess.PIPE, text=True, encoding='utf-8')
threading.Thread(target=read_host, daemon=True).start()
try:
    pin = pins.get(timeout=20)
    with sync_playwright() as pw:
        browser = pw.chromium.launch(executable_path=os.getenv('CHROMIUM'))
        # Only this isolated test context accepts the ephemeral loopback certificate.
        ctx = browser.new_context(ignore_https_errors=True, viewport={'width': 1400, 'height': 920})
        page = ctx.new_page()
        page.on('pageerror', lambda error: print('page error', error))
        page.on('console', lambda msg: print('console', msg.text) if msg.type == 'error' else None)
        page.goto(url)
        page.fill('#pin', '000000000000')
        page.click('#join')
        page.get_by_text("配对码无效", exact=False).wait_for()
        for mode in ('jpeg', 'cpu', 'auto'):
            page.select_option('#mode', mode)
            page.select_option('#playback', 'mse' if mode == 'cpu' else 'direct')
            page.fill('#pin', pin)
            page.click('#join')
            try:
                page.wait_for_selector('#stage', timeout=22000)
                page.wait_for_timeout(2100)
                print(mode, page.text_content('#stats'))
                assert page.is_visible('#stage')
                assert re.search(r'[1-9]\d* fps', page.text_content('#stats'))
                assert '收到 ' in page.text_content('#stats')
                if mode == 'auto':
                    assert '逐帧' in page.text_content('#stats')
                    page.wait_for_timeout(2600)
                    assert page.is_visible('canvas')
                    assert re.search(r'显示 [1-9]\d* fps', page.text_content('#stats'))
                elif mode == 'cpu':
                    page.wait_for_timeout(5800)
                    assert page.eval_on_selector("video", "el => el.currentTime") > 6
                else:
                    assert page.eval_on_selector('canvas', "el => el.getContext('2d').getImageData(90,60,1,1).data[3] === 255")
                if not page.is_visible('#leave'):
                    page.click('#menu')
                page.click('#leave')
                page.wait_for_selector('#join')
            except Exception:
                print(page.text_content('#status'))
                raise
            old_pin = pin
            pin = pins.get(timeout=5)
            page.fill('#pin', old_pin)
            page.click('#join')
            page.get_by_text("配对码无效", exact=False).wait_for()
        browser.close()
finally:
    host.terminate()
    host.wait(timeout=10)
