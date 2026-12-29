"""Run against a dedicated ExtendScreen test listener."""
import json
import socket
import sys
import time
import unittest

ADDRESS = (sys.argv[1], int(sys.argv[2]))
HELLO = b'{"type":"hello","version":1,"width":2800,"height":1840}'
ACK = {"type": "hello_ack", "version": 1}


def connect():
    return socket.create_connection(ADDRESS, timeout=8)


def receive(sock):
    with sock.makefile('rb') as reader:
        return json.loads(reader.readline(4097))


class Handshake(unittest.TestCase):
    def closed(self, sock):
        try:
            self.assertEqual(sock.recv(1), b'')
        except ConnectionResetError:
            pass

    def test_reconnect(self):
        for _ in range(3):
            with connect() as sock:
                sock.sendall(HELLO + b'\n')
                self.assertEqual(receive(sock), ACK)

    def test_fragmented(self):
        with connect() as sock:
            for byte in HELLO + b'\n':
                sock.sendall(bytes([byte]))
                time.sleep(.002)
            self.assertEqual(receive(sock), ACK)
            sock.settimeout(.2)
            with self.assertRaises(socket.timeout):
                sock.recv(1)

    def test_boundary(self):
        with connect() as sock:
            sock.sendall(HELLO.ljust(4096) + b'\n')
            self.assertEqual(receive(sock), ACK)

    def test_version(self):
        with connect() as sock:
            sock.sendall(b'{"type":"hello","version":2}\n')
            self.assertEqual(receive(sock), {"type": "error", "code": "unsupported_version"})
            self.closed(sock)

    def test_invalid(self):
        for data in (b' ' * 4097, b'{\n', b'[]\n', b'\xff\n', b'{}\n',
                     HELLO.replace(b'2800', b'0') + b'\n',
                     HELLO.replace(b'1840', b'"1"') + b'\n',
                     HELLO[:-1] + b',"width":1}\n'):
            with self.subTest(prefix=data[:60]), connect() as sock:
                sock.sendall(data)
                self.closed(sock)

    def test_timeout_and_concurrent_connection(self):
        with connect() as slow:
            start = time.monotonic()
            slow.sendall(b'{')
            with connect() as other:
                other.sendall(HELLO + b'\n')
                self.assertEqual(receive(other), ACK)
            self.closed(slow)
            self.assertGreaterEqual(time.monotonic() - start, 4.5)


if __name__ == '__main__':
    unittest.main(argv=sys.argv[:1], verbosity=2)
