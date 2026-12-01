"""Copies the approved painted hero portraits into the game.

Source: D:/Unity/Konseptit/Muotokuvat/approved/<Name>.png (1024 px square, made with gen.js there).
Target: Assets/Resources/HeroPortraits/<ClassType>.png, 512 px square (the WebGL max size in the .meta).
The .meta files (GUIDs) stay, so the class assets, hero select, combat orb and party frames keep their links.
Swap a picture: replace approved/<Name>.png (or the PNG in Resources directly) and run this again.

    python Tools/Portraits/install_hero_portraits.py [source_dir]
"""
import os
import sys
from PIL import Image

HEROES = {  # ClassType -> name in the approved folder
    "Warrior": "Roland", "Mage": "Elisa", "Rogue": "Sylvaine", "Pirate": "Bram", "Cleric": "Maren",
    "Ranger": "Kestrel", "Barbarian": "Grisa", "Bard": "Fennick", "Druid": "Wren", "Warlock": "Vesper",
}
SIZE = 512

repo = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
src = sys.argv[1] if len(sys.argv) > 1 else "D:/Unity/Konseptit/Muotokuvat/approved"
dst = os.path.join(repo, "Assets", "Resources", "HeroPortraits")
for cls, name in HEROES.items():
    path = os.path.join(src, name + ".png")
    if not os.path.exists(path):
        print("skip", cls, "(no", path + ")")
        continue
    img = Image.open(path).convert("RGB")
    w, h = img.size
    side = min(w, h)
    img = img.crop(((w - side) // 2, (h - side) // 2, (w + side) // 2, (h + side) // 2))
    img.resize((SIZE, SIZE), Image.LANCZOS).save(os.path.join(dst, cls + ".png"), optimize=True)
    print(cls, "<-", name)
