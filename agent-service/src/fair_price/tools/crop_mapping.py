"""
Curated crop -> Dambulla DEC product names.

Name similarity is not good enough for money: it matched "Coconut" to "King Coconut"
(a drinking nut) and "Potatoes"/"Onions" to the imported lines. Every crop this app
knows is listed here explicitly. `None` means "not traded at Dambulla DEC": use the
offline estimate and do not guess.
"""

TOMATO = "Tomato"
CARROT = "Nuwaraeliya Carrot"
POTATO = "Potatoes - Nuwaraeliya"
BIG_ONION = "Big Onion Lanka"
RED_ONION = "Red Onion- Lanka"
GREEN_CHILI = "Green Chili"

CROP_TO_PRODUCT: dict[str, str | None] = {
    "tomato": TOMATO,
    "tomatoes": TOMATO,
    "carrot": CARROT,
    "carrots": CARROT,
    "potato": POTATO,
    "potatoes": POTATO,
    "onion": BIG_ONION,
    "onions": BIG_ONION,
    "big onion": BIG_ONION,
    "red onion": RED_ONION,
    "chili": GREEN_CHILI,
    "green chili": GREEN_CHILI,
    "dry chillies": "Dry Chillies",
    "banana (ambul)": "Banana - Abul",  # spelled "Abul" by the source
    "coconut": "Coconut",
    "leeks": "Leeks",
    "cabbage": "Cabbage",
    "pumpkin": "Pumpkin - Malashian",
    "beans": "Beans",
    "papaya": "Papaya",
    "mango": "Mango - Karatha Kolomban",
    "brinjal": "Brinjal",
    "brinjal (eggplant)": "Brinjal",
    "lime": "Lime",
    "rice": None,
    "rice (keeri samba)": None,
    "tea": None,
    "tea (bop)": None,
    "cinnamon": None,
    "cinnamon (alba)": None,
    "pepper (black)": None,
    "drumstick (murunga)": None,
}
