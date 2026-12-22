"""Writes albion.json for the medallion map: each region's medallion centre beside its printed name banner on the map art,
in the map's design units (1254x1007; albion.webp is that shape at 2560x2055), the DLC regions that are not on the map as
dock entries, and a preview with the medallions drawn in. Usage: place_medallions.py write  (or: place_medallions.py preview)
"""
import json, sys
from PIL import Image, ImageDraw
M = 'Godot/assets/ui/worldmap/'
R = 34
SIZE = (1254, 1007)
regions = [
 ("rookridge","Rookridge",682,187),
 ("oakfield","Oakfield",1062,80),
 ("bower_lake","Bower Lake",520,456),
 ("bowerstone_cemetery","Bowerstone Cemetery",668,358),
 ("bowerstone_market","Bowerstone Market",845,617),
 ("bowerstone_old_town","Bowerstone Old Town",768,446),
 ("brightwood","Brightwood",392,344),
 ("wraithmarsh","Wraithmarsh",284,320),
 ("bloodstone","Bloodstone",262,536),
 ("bandit_coast","Bandit Coast",546,615),
 ("westcliff","Westcliff",682,708),
 ("guild_cave","Guild Cave",722,526),
 ("knothole_island","Knothole Island",950,890),
 ("fairfax_gardens","Fairfax Gardens",1100,366),
]
dock = [("snowglobe","Snowglobe"),("cursed_skull","Cursed Skull"),("tattered_spire","Tattered Spire"),("colosseum","Colosseum")]
data = {"size":list(SIZE),"medallion":2*R,"regions":
  [{"id":i,"label":l,"x":x,"y":y,"icon":f"icons/{i}.png"} for i,l,x,y in regions] +
  [{"id":i,"label":l,"dock":True,"icon":f"icons/{i}.png"} for i,l in dock]}
if sys.argv[1:] == ["write"]:
    open(M+'albion.json','w').write(json.dumps(data, indent=1)+"\n")
im = Image.open(sys.argv[2] if len(sys.argv)>2 else M+'albion.webp').convert('RGBA').resize(SIZE, Image.LANCZOS)
for i,l,x,y in regions:
    md = Image.open(M+f'icons/{i}.png').resize((2*R,2*R), Image.LANCZOS)
    im.alpha_composite(md,(x-R,y-R))
im.convert('RGB').save('albion_preview.jpg', quality=85)
