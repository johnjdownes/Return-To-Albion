"""Writes albion.json for the medallion map: each region's medallion centre beside its printed name banner on albion.jpg
(1254x1254 pixels), the DLC regions that are not on the map as dock entries (drawn in the art's empty bottom strip, DOCK_BAND), and a preview
with the medallions drawn in. Usage: place_medallions.py write  (or: place_medallions.py preview)
"""
import json, sys
from PIL import Image, ImageDraw
M = 'Godot/assets/ui/worldmap/'
R = 34
regions = [
 ("rookridge","Rookridge",682,187),
 ("oakfield","Oakfield",1062,80),
 ("bower_lake","Bower Lake",520,456),
 ("bowerstone_cemetery","Bowerstone Cemetery",668,358),
 ("bowerstone_market","Bowerstone Market",845,578),
 ("bowerstone_old_town","Bowerstone Old Town",806,436),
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
# The art's empty strip along the bottom (top and bottom edge, design units, y down) where the dock row stands.
DOCK_BAND = [1004, 1240]
data = {"size":[1254,1254],"medallion":2*R,"dock_band":DOCK_BAND,"regions":
  [{"id":i,"label":l,"x":x,"y":y,"icon":f"icons/{i}.png"} for i,l,x,y in regions] +
  [{"id":i,"label":l,"dock":True,"icon":f"icons/{i}.png"} for i,l in dock]}
if sys.argv[1:] == ["write"]:
    open(M+'albion.json','w').write(json.dumps(data, indent=1)+"\n")
im = Image.open(sys.argv[2] if len(sys.argv)>2 else M+'albion.jpg').convert('RGBA')
for i,l,x,y in regions:
    md = Image.open(M+f'icons/{i}.png').resize((2*R,2*R), Image.LANCZOS)
    im.alpha_composite(md,(x-R,y-R))
im.convert('RGB').save('albion_preview.jpg', quality=85)
