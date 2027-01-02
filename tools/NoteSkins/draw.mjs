// Offline artwork source. With @resvg/resvg-js 2.6.2 available, run this file
// from the repository root. The build and game only use the checked-in PNGs.
import { Resvg } from '@resvg/resvg-js'
import { writeFileSync } from 'node:fs'

const white = '#fff'
const circle = (r, fill, stroke = 'none', width = 0) =>
  `<circle cx="80" cy="80" r="${r}" fill="${fill}" stroke="${stroke}" stroke-width="${width}"/>`
const rect = (x, y, w, h, color) =>
  `<rect x="${x}" y="${y}" width="${w}" height="${h}" fill="${color}"/>`

function sheet(name, height, cells) {
  const art = cells.map((cell, i) => `<g transform="translate(0 ${height * i})">${cell}</g>`).join('')
  const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="160" height="${height * cells.length}">${art}</svg>`
  writeFileSync('src/Library/Skins/Notes/' + name + '.png', new Resvg(svg).render().asPng())
}

// Draw both strokes over the whole silhouette so the stem meets the arms cleanly.
const arrow = path => (face, rim = white) => {
  const stroke = (color, width) =>
    `<path d="${path}" fill="none" stroke="${color}" stroke-width="${width}" stroke-linejoin="round" stroke-linecap="round"/>`
  return stroke(rim, 59) + stroke(face, 50)
}

function diamond(face, rim = white) {
  const shape = (color, width) =>
    `<path d="M80 24L136 80 80 136 24 80Z" fill="${color}" stroke="${color}" stroke-width="${width}" stroke-linejoin="round"/>`
  return shape(rim, 42) + shape(face, 33)
}

// Each shape has a tap, two receptor states and a grey long note head.
const keys = (draw, face) => [draw(face), draw('#000', '#808080'), draw('#242424'), draw('#a4a4a4')]
const up = arrow('M32 80L80 32 128 80 M80 32V128')
// A rotated up arrow would shrink and shift towards one corner of the lane.
const diagonal = arrow('M32 116V32H116 M32 32L128 128')
sheet('arrow', 160, [
  ...keys(up, '#cd7fd7'), up('#bda6c0'), ...keys(diamond, '#ffda85'), ...keys(diagonal, '#bda6c0')
])

for (const [i, [face, rim]] of [
  ['#41ecdf', '#14a5c7'], ['#ff94cc', '#ec5298'], ['#ffe972', '#fa952c']
].entries()) sheet('soda' + i, 160, [
  circle(72, face), circle(74, '#21243c', rim, 6), circle(74, rim, white, 6)
])

for (const [i, face] of [white, '#4dccff', '#ffda58'].entries())
  sheet('frost' + i, 56, [
    rect(2, 0, 156, 56, face), rect(0, 26, 160, 4, '#a1aaba'), rect(2, 22, 156, 12, face)
  ])
