"""Writes albion.json for the medallion map: each region's medallion centre beside its printed name banner on albion.jpg
(1254x1254 pixels), the DLC regions that are not on the map as dock entries, and a preview
with the medallions drawn in. Usage: place_medallions.py write  (or: place_medallions.py preview)
"""
import json, sys
from PIL import Image, ImageDraw
M = 'Godot/assets/ui/worldmap/'
R = 34
regions = [
 ("rookridge","Rookridge",585,205),
 ("oakfield","Oakfield",1040,190),
 ("bower_lake","Bower Lake",495,350),
 ("bowerstone_cemetery","Bowerstone Cemetery",955,365),
 ("bowerstone_market","Bowerstone Market",520,480),
 ("bowerstone_old_town","Bowerstone Old Town",952,488),
 ("brightwood","Brightwood",1048,640),
 ("wraithmarsh","Wraithmarsh",312,548),
 ("bloodstone","Bloodstone",320,758),
 ("bandit_coast","Bandit Coast",950,718),
 ("westcliff","Westcliff",828,822),
 ("guild_cave","Guild Cave",958,912),
 ("knothole_island","Knothole Island",585,1050),
 ("fairfax_gardens","Fairfax Gardens",790,1065),
]
dock = [("snowglobe","Snowglobe"),("cursed_skull","Cursed Skull"),("tattered_spire","Tattered Spire"),("colosseum","Colosseum")]
data = {"size":[1254,1254],"medallion":2*R,"regions":
  [{"id":i,"label":l,"x":x,"y":y,"icon":f"icons/{i}.png"} for i,l,x,y in regions] +
  [{"id":i,"label":l,"dock":True,"icon":f"icons/{i}.png"} for i,l in dock]}
if sys.argv[1:] == ["write"]:
    open(M+'albion.json','w').write(json.dumps(data, indent=1)+"\n")
im = Image.open(sys.argv[2] if len(sys.argv)>2 else M+'albion.jpg').convert('RGBA')
for i,l,x,y in regions:
    md = Image.open(M+f'icons/{i}.png').resize((2*R,2*R), Image.LANCZOS)
    im.alpha_composite(md,(x-R,y-R))
im.convert('RGB').save('albion_preview.jpg', quality=85)
