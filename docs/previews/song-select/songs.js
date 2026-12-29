// HTML mock data. Artwork indices address the two-column cover atlas.
// Difficulties: key count, name, stars, notes, long notes, personal best.
const home = '../../../game/assets/home/';
const songs = [
  { title:'Midnight Drive', artist:'Ryo K.', mapper:'Mizu', art:5, bpm:172, length:193,
    charts:[[4,'Drive',3.22,932,80],[7,'Overtake',5.81,1680,160,'A']] },
  { title:'桜の記憶', artist:'Haru feat. Yui', mapper:'Aoi', art:0, bpm:152, length:205, liked:true,
    charts:[[4,'Spring',1.82,624,42],[4,'Bloom',3.61,1096,86,'S'],[7,'桜吹雪',5.48,1754,141]] },
  { title:'Re:sonance', artist:'Kurokotei', mapper:'Luna', art:1, bpm:180, length:162,
    charts:[[4,'Hard',3.69,1212,67],[4,'Insane',4.87,1440,103,'A'],[7,'Rebirth',6.21,1956,196],[7,'Another',7.06,2582,217]] },
  { title:'Blue Signal', artist:'YOKKO', mapper:'YOKKO', art:'blue-signal', bpm:128, length:154, clip:'blue_signal',
    charts:[[4,'Normal',2.16,492,48,'S'],[4,'Insane',4.32,1024,128,'S'],[7,'Another',5.76,1512,164,'A']] },
  { title:'Waterfall', artist:'YOKKO', mapper:'Rin', art:'waterfall-cute', bpm:108, length:178, clip:'waterfall', liked:true,
    charts:[[4,'Easy',1.24,384,21],[4,'Hard',3.14,753,94,'A'],[7,'Cascade',4.68,1257,123]] },
  { title:'Crimson Fang', artist:'Vermilion', mapper:'Kitsu', art:3, bpm:204, length:216,
    charts:[[4,'Fury',4.96,1618,140],[7,'Inferno',6.52,2386,248],[7,'Oni',7.72,2898,308]] },
  { title:'月明かりの猫', artist:'Tsukimi', mapper:'Mika', art:4, bpm:138, length:189, liked:true,
    charts:[[4,'Starlight',2.31,614,85],[4,'Moonrise',3.78,926,99,'S']] },
  { title:'Verdant Echoes', artist:'Sylvan', mapper:'Mizu', art:2, bpm:162, length:231,
    charts:[[7,'Forest',3.04,736,137],[7,'Guardian',5.04,1652,215,'A']] },
  { title:'Summer Soda', artist:'Nami', mapper:'Nana', art:'seaside', bpm:156, length:141,
    charts:[[4,'Bubbles',1.91,418,32],[4,'Splash',3.92,938,89],[7,'Sunset',5.36,1358,115]] }
];

const recent = [songs[3], songs[2], songs[4], songs[6], songs[1], songs[7], songs[0]];

function cover(art) {
  if (typeof art === 'string') {
    return `<div class="art" style="background-image:url('${home}${art}.png')"></div>`;
  }
  return `<div class="art atlas" style="--col:${art % 2};--row:${Math.floor(art / 2)}"></div>`;
}

// 86 RMS samples per bundled clip, scaled to the 36-unit waveform height.
const envelopes = {
  blue_signal:[30,6,30,16,33,31,8,15,25,20,32,13,14,27,20,23,32,5,25,13,27,29,8,17,22,23,33,20,9,26,19,26,28,7,24,21,24,33,13,13,17,23,17,30,6,27,15,29,30,8,15,29,22,32,14,14,27,21,23,29,4,24,13,28,28,6,11,19,17,28,16,5,22,14,23,23,4,18,17,20,29,8,9,16,20,16],
  waterfall:[28,6,25,16,20,28,8,15,23,23,21,11,12,21,25,12,26,4,26,14,16,25,8,14,21,21,21,18,9,22,22,14,27,7,19,24,19,24,8,14,19,20,7,29,7,26,16,19,31,8,15,28,24,20,10,12,21,33,13,26,4,23,13,16,22,6,13,16,19,16,15,5,22,15,14,24,4,18,15,17,20,7,11,15,19,7]
};
