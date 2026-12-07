// Top-down view of a run: the player holding the centre while the swarm closes in.
const ENEMIES: ReadonlyArray<readonly [x: number, y: number, size: number]> = [
  [96, 92, 11], [128, 64, 7], [310, 108, 13], [338, 150, 7], [66, 238, 8],
  [92, 286, 12], [250, 332, 9], [292, 306, 7], [214, 62, 8], [344, 252, 10],
];

const SHOTS: ReadonlyArray<readonly [x1: number, y1: number, x2: number, y2: number]> = [
  [181, 183, 154, 157], [140, 144, 118, 122], [225, 181, 255, 158], [270, 146, 290, 130],
];

export default function ArenaScope({ className = "" }: Readonly<{ className?: string }>) {
  return (
    <svg viewBox="0 0 400 400" aria-hidden="true" focusable="false" className={className}>
      <path d="M120 8H280L392 120V280L280 392H120L8 280V120Z" className="fill-deck stroke-edge" strokeWidth="2" />
      <g className="fill-none stroke-rail" strokeWidth="1.5">
        <circle cx="200" cy="200" r="58" />
        <circle cx="200" cy="200" r="112" />
        <circle cx="200" cy="200" r="166" strokeDasharray="2 10" />
      </g>
      <circle cx="200" cy="200" r="166" className="arena-pulse fill-none stroke-arc" strokeWidth="3" />
      <g className="stroke-arc" strokeWidth="4" strokeLinecap="round">
        {SHOTS.map(([x1, y1, x2, y2]) => (
          <line key={`${x1}-${y1}`} x1={x1} y1={y1} x2={x2} y2={y2} />
        ))}
      </g>
      <g className="fill-pulse">
        {ENEMIES.map(([x, y, size]) => (
          <rect key={`${x}-${y}`} x={x - size / 2} y={y - size / 2} width={size} height={size} transform={`rotate(45 ${x} ${y})`} />
        ))}
      </g>
      <circle cx="200" cy="200" r="13" className="fill-frost stroke-arc" strokeWidth="5" />
    </svg>
  );
}
