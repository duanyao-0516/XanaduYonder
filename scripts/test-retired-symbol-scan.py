#!/usr/bin/env python3
"""Exercise the APK/IPA binary symbol gate on its supported encodings and block boundary."""
from io import BytesIO
from pathlib import Path
import runpy
import unittest


scan_stream = runpy.run_path(str(Path(__file__).with_name("verify-removed-games.py")))["scan_stream"]


class RetiredSymbolScan(unittest.TestCase):
    def test_signature_encodings_and_spelling(self):
        symbols = (
            "XanaduYonder.Runtime.AgeOfWar", "com/xanaduyonder/kingdomrush", "org/libsdl/app",
            "org.love2d.", "FruitSliceBridge", "AgeOfWarTwoBattle", "EnsureKingdomRush",
            "ShowAgeOfWarSelection", "assets\\classic-gold-miner\\", "Assets/Resources/AgeOfWar/One",
            "KingdomRush/Logo", "Lobby/Icons/fruit-slice", "SDL_ENV.SDL_ANDROID_ALLOW_RECREATE_ACTIVITY",
            "kingdomrush.unity_activity",
        )
        for symbol in symbols:
            for encoding in ("ascii", "utf-16le", "utf-16be"):
                for spelling in (symbol, symbol.swapcase()):
                    with self.subTest(symbol=spelling, encoding=encoding):
                        self.expect_rejected(spelling.encode(encoding), spelling)

    def test_symbol_crosses_read_boundary(self):
        symbol = "XanaduYonder.Runtime.ClassicGoldMiner"
        for encoding in ("ascii", "utf-16le", "utf-16be"):
            encoded = symbol.encode(encoding)
            data = b"\xff" * (1024 * 1024 - len(encoded) // 2) + encoded
            self.expect_rejected(data, symbol)

    def test_raw_match_takes_priority_over_earlier_utf16_in_same_block(self):
        data = "AgeOfWarPage".encode("utf-16le") + b"--FruitSliceBridge"
        self.expect_rejected(data, "FruitSliceBridge")

    def test_active_game_and_nonmatching_binary(self):
        data = b"XanaduYonder.Runtime.GoldMiner--" + "AgeOfWisdomPage".encode("utf-16be")
        scan_stream(BytesIO(data + b"\0\xff" * 10000), "source")

    def expect_rejected(self, data, spelling):
        with self.assertRaises(ValueError) as error:
            scan_stream(BytesIO(data), "fixture")
        self.assertEqual(str(error.exception), "Retired runtime/resource symbol in fixture: " + spelling)


if __name__ == "__main__":
    unittest.main()
