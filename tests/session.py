"""Security and session checks. Only connects to a server launched by this test."""
import json
import threading
import socket
import ssl
import subprocess

from websockets.sync.client import connect
from websockets.exceptions import ConnectionClosed, InvalidStatus

with socket.socket() as s:
    s.bind(('127.0.0.1', 0))
    port = s.getsockname()[1]

host = subprocess.Popen(['dotnet', 'windows/bin/Debug/net10.0/ExtendScreen.Host.dll',
                         'screen', '127.0.0.1', '0', str(port)], stdout=subprocess.PIPE,
                        text=True, encoding='utf-8')
origin = f'https://127.0.0.1:{port}'


def open_ws(actual_origin=origin):
    return connect(f'wss://127.0.0.1:{port}/view', origin=actual_origin, ssl=context,
                   open_timeout=15, close_timeout=4, proxy=None)


def auth(ws, key):
    ws.send(json.dumps(dict(key=key, mode='jpeg', width=1400, fps=15)))


def denied(ws, status):
    try:
        ws.recv(timeout=5)
        raise AssertionError('unauthorized data received')
    except ConnectionClosed as exc:
        if status:
            assert exc.rcvd and exc.rcvd.code == status


try:
    for line in host.stdout:
        if line.startswith('PIN '):
            pin = line.split()[1]
            break
    # Pin the server certificate obtained directly from this test's loopback listener.
    cert = ssl.get_server_certificate(('127.0.0.1', port))
    context = ssl.create_default_context(cadata=cert)
    context.verify_flags &= ~ssl.VERIFY_X509_STRICT
    try:
        with open_ws('https://unrelated.invalid'):
            raise AssertionError('unexpected origin accepted')
    except InvalidStatus as exc:
        assert exc.response.status_code == 403
    with open_ws() as invalid:
        invalid.send('x' * 1025)
        denied(invalid, None)
    with open_ws() as session:
        auth(session, pin)
        resume = json.loads(session.recv(timeout=5))['resume']
        assert not json.loads(session.recv(timeout=12))['touch']
        assert isinstance(session.recv(timeout=5), bytes)
        def drain():
            try:
                for _ in range(2000):
                    session.recv(timeout=10)
            except ConnectionClosed:
                ended.set()
        ended = threading.Event()
        reader = threading.Thread(target=drain, daemon=True)
        reader.start()
        with open_ws() as second:
            auth(second, resume)
            denied(second, 4009)
        session.send(json.dumps(dict(kind='tap', x=0, y=0)))
        assert ended.wait(10), 'input was not rejected'
    with open_ws() as retry:
        auth(retry, resume)
        assert json.loads(retry.recv(timeout=5))['resume'] == resume
    print('Origin, size, session exclusivity, input denial and reconnect passed')
finally:
    host.terminate()
    host.wait(timeout=10)
