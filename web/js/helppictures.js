// The small moving pictures of the help. MADE from Gui/HelpPictures.cs by "node tools/helppictures.mjs": change it there.
const { sin: Sin, cos: Cos, floor: Floor, sqrt: Sqrt, exp: Exp, pow: Pow, abs: Abs, min: Min, max: Max } = Math;

/** The pictures, drawn with the given tools (see helpview.js). Returns the function that draws one by its name. */
export function pictures({ D, G, R, A, L, V, Q, O, Oval, W, Touch, X, Whole, H, Mix, N, Strokes, Corners, At, colours }) {
  const { Ivory, Gray, White, Aqua, Blue, Gold, Good, Bad, Neutral, Warm, Core1, Violet, Lilac, Wave, Wing, Night0, NightBlue, Morning, Dreamy, Paper, Slate, Blue0, Panel0, Edge0, Button0, Button1 } = colours;

  /** Draws the picture with this name at the time t (seconds). False: there is none. */
  function Picture(id, t)
  {
      switch (id)
      {
          case "turn": Turn(t); return true;
          case "zoom": Zoom(t); return true;
          case "choose": Choose(t); return true;
          case "hover": Hover(t); return true;
          case "speed": Speed(t); return true;
          case "mindset": Mindset(t); return true;
          case "overview": Overview(t); return true;
          case "tour": Tour(t); return true;
          case "music": Music(t); return true;
          case "listen": Listen(t); return true;
          case "hide": Hide(t); return true;
          case "theses": ThesesAndProof(t); return true;
          case "birth": Birth(t); return true;
          case "mind": TheMind(t); return true;
          case "reality": OneReality(t); return true;
          case "mine": Mine(t); return true;
          case "thread": Thread(t); return true;
          case "ring": LifeRing(t); return true;
          case "seed": Seed(t); return true;
          case "glow": Shell(t); return true;
          case "street": Street(t); return true;
          case "prison": Prison(t); return true;
          case "power": Power(t); return true;
          case "addiction": Addiction(t); return true;
          case "criminal": Criminal(t); return true;
          case "seclusion": Seclusion(t); return true;
          case "alien": Alien(t); return true;
          case "rare": Rare(t); return true;
          case "eclipse": Eclipse(t); return true;
          case "unison": Unison(t); return true;
          case "sparks": Sparks(t); return true;
          case "ages": Ages(t); return true;
          case "figure": Figure(t); return true;
          case "echo": Echo(t); return true;
          case "thought": Thought(t); return true;
          case "kin": Kin(t); return true;
          case "feel": SoftThread(t, H(335, .28, 1), 200, 280); return true;
          case "handed": SoftThread(t, H(39, .4, 1), 40, 120); return true;
          case "phase": Phase(t); return true;
          case "knot": KnotOfPoints(t); return true;
          case "night": Night(t); return true;
          case "feedback": Feedback(t); return true;
          case "sleep": Sleep(t); return true;
          case "dream": Dream(t); return true;
          case "decision": Decision(t); return true;
          case "result": Result(t); return true;
          case "rebirth": Rebirth(t); return true;
          case "bluescreen": Bluescreen(t); return true;
          case "star": NewStar(t); return true;
          case "dots": LogDots(t); return true;
          case "moonsun": MoonSun(t); return true;
          case "system": SystemNote(t); return true;
          case "list": RealityList(t); return true;
          case "curve": Curve(t); return true;
          case "light": SkyLight(t, Gold); return true;
          case "ableglow": SkyLight(t, Violet); return true;
          case "minds": Minds(t); return true;
          case "shapes": Shapes(t); return true;
          case "play": Play(t); return true;
          case "duet": Duet(t); return true;
          case "infinity": Infinity(t); return true;
          case "spiral": Spiral(t); return true;
          case "expanse": Expanse(t); return true;
          case "edge": Edge(t); return true;
          case "sights": Sights(t); return true;
          case "afterglow": Afterglow(t); return true;
          case "cradle": Cradle(t); return true;
          case "trail": Trail(t); return true;
          case "arcecho": ArcBetween(t, Wave, 30, false); return true;
          case "arcstory": ArcBetween(t, Lilac, 24, true); return true;
          case "archeir": ArcBetween(t, Good, 34, false); return true;
          case "candle": Candle(t); return true;
          case "symphony": Symphony(t); return true;
          case "gift": Gift(t); return true;
          case "book": Book(t); return true;
          case "gallery": Gallery(t); return true;
          case "wishes": Wishes(t); return true;
          case "memories": Memories(t); return true;
          case "universe": Universe(t); return true;
          case "aistate": AiState(t); return true;
          case "ailine": AiLine(t); return true;
          case "aimark": AiMark(t); return true;
          case "aispeech": AiSpeech(t); return true;
          case "aisketch": AiSketch(t); return true;
          case "aihand": AiHand(t); return true;
          case "aiwait": AiWait(t); return true;
      }
      return false;
  }

  // ---------------------------------------------------------------- what comes up again and again

  function Frac(x) { return x - Floor(x); }

  /** From 0 to 1 while x runs from a to b, softly at both ends. */
  function Ramp(x, a, b) { let v = Min(1, Max(0, (x - a) / (b - a))); return v * v * (3 - 2 * v); }

  /** There from a to b, coming and going within "soft". */
  function Span(x, a, b, soft) { return Ramp(x, a, a + soft) * (1 - Ramp(x, b - soft, b)); }

  function Mid(a, b, v) { return a + (b - a) * v; }

  /** A reality: a pale shell with a bright rim, and points of light moving inside. "calm" lays them down. */
  function Bubble(x, y, r, hue, points, t, a, calm, light)
  {
      if (r < 1 || a <= 0) return;
      G(x, y, r * 1.5, H(hue, .5, light), .16 * a);
      D(x, y, r, H(hue, .55, .55 * light), .22 * a);
      R(x, y, r * .95, r * .1, H(hue, .45, light), .16 * a);
      R(x, y, r, 1.1, H(hue, .35, light), .62 * a);
      if (r > 12) A(x, y, r * .84, 1.3, 212, 255, Ivory, .4 * a * light);
      for (let k = 0; k < points; k++)
      {
          let turn = N(k, 9) * 6.283 + t * (.5 + .8 * N(k, 10)) * (k % 2 === 0 ? 1 : -1);
          let far = r * (.18 + .58 * N(k, 11));
          let px = Mid(Cos(turn) * far, (N(k, 12) - .5) * r * 1.1, calm);
          let py = Mid(Sin(turn) * far, r * (.74 - .14 * N(k, 13)), calm);
          if (r > 12) G(x + px, y + py, r * .17, H(hue, .5, light), .4 * a);
          D(x + px, y + py, Max(.9, r * .05), H(hue, .2, Min(1, light + .1)), a);
      }
  }

  /** The Mind: a warm ball of light, its rays turn slowly and breathe. */
  function Core(x, y, r, t, a)
  {
      G(x, y, r * 3.2 * (1 + .05 * Sin(t * .9)), Warm, .5 * a);
      for (let k = 0; k < 16; k++)
      {
          let turn = k * .3927 + t * .1 + .1 * Sin(t * .7 + k), reach = r * (1.35 + .4 * N(k, 21) + .16 * Sin(t * 1.1 + k * 2));
          L(x + Cos(turn) * r * .9, y + Sin(turn) * r * .9, x + Cos(turn) * reach, y + Sin(turn) * reach, Max(.8, r * .06), Gold, .4 * a);
      }
      D(x, y, r, Core1, a);
  }

  /** A mind in the distance: a bright ball of light. */
  function Far(x, y, r, hue, a)
  {
      G(x, y, r * 3.4, H(hue, .35, 1), .6 * a);
      D(x, y, r, H(hue, .1, 1), a);
  }

  /** The mouse pointer; "press" (0 to 1) lets a ring go out from its tip. */
  function Pointer(x, y, press, a)
  {
      if (press > 0 && press < 1) R(x, y, 3 + 11 * press, 1.4, Aqua, (1 - press) * a);
      // On a touch screen a fingertip takes its place.
      if (Touch()) { G(x, y, 13, Ivory, .5 * a); D(x, y, 5.5, Ivory, .55 * a); R(x, y, 6.5, 1.2, Ivory, .9 * a); return; }
      V(x, y, x, y + 14, x + 3.4, y + 10.6, Ivory, a);
      V(x, y, x + 3.4, y + 10.6, x + 9.6, y + 9.6, Ivory, a);
      L(x + 3.8, y + 9.6, x + 6.4, y + 15.4, 2.2, Ivory, a);
  }

  function Star4(x, y, r, c, a)
  {
      let s = r * .24;
      V(x, y - r, x - s, y, x + s, y, c, a); V(x, y + r, x + s, y, x - s, y, c, a);
      V(x - r, y, x, y + s, x, y - s, c, a); V(x + r, y, x, y - s, x, y + s, c, a);
  }

  /** A small light as on the buttons when something new waits. */
  function NewLight(x, y, t, a)
  {
      let pulse = .5 + .5 * Sin(t * 1.9);
      G(x, y, 11 + 3 * pulse, Gold, .6 * a);
      D(x, y, 2.7 + .7 * pulse, Gold, a);
  }

  function Moon(x, y, r, c, a)
  {
      for (let k = 0; k < 18; k++)
      {
          // A band of triangles from horn to horn, widest in the middle.
          let v0 = k / 18, v1 = (k + 1) / 18, a0 = .32 + v0 * 4.42, a1 = .32 + v1 * 4.42, in0 = r * (1 - .62 * Sin(v0 * 3.1416)), in1 = r * (1 - .62 * Sin(v1 * 3.1416));
          V(x + Cos(a0) * r, y + Sin(a0) * r, x + Cos(a1) * r, y + Sin(a1) * r, x + Cos(a1) * in1, y + Sin(a1) * in1, c, a);
          V(x + Cos(a0) * r, y + Sin(a0) * r, x + Cos(a1) * in1, y + Sin(a1) * in1, x + Cos(a0) * in0, y + Sin(a0) * in0, c, a);
      }
  }

  function Sun(x, y, r, t, c, a)
  {
      D(x, y, r * .5, c, a);
      for (let k = 0; k < 8; k++)
      {
          let turn = k * .7854 + t * .12;
          L(x + Cos(turn) * r * .74, y + Sin(turn) * r * .74, x + Cos(turn) * r, y + Sin(turn) * r, Max(1, r * .16), c, a);
      }
  }

  /** The sign of an open decision: a butterfly in a round frame. */
  function Butterfly(x, y, r, t, a)
  {
      D(x, y, r, Night0, .8 * a);
      R(x, y, r, 1.2, Wing, .8 * a);
      let w = r * .66 * (.72 + .28 * Sin(t * 2.4)), h = r * .66;
      for (let side = -1; side <= 1; side += 2)
      {
          V(x, y, x + side * w * .95, y - h, x + side * w * 1.05, y - h * .12, Wing, a);
          V(x, y, x + side * w * .98, y - h * .12, x + side * w * .55, y + h * .82, Wing, a);
      }
      L(x, y - h * .55, x, y + h * .6, 1.2, Wing, a);
  }

  /** A symbol from the dreams (18 units wide). "shown": how much of its strokes is there; "slip": how far the hand slips. */
  function Symbol(name, x, y, s, width, c, a, shown, slip, seed)
  {
      let count = Strokes(name);
      let left = shown * count;
      for (let p = 0; p < count; p++)
      {
          let corners = Corners(name, p);
          let drawn = Min(1, Max(0, left - p)) * (corners - 1);
          for (let k = 1; k < corners; k++)
          {
              let part = Min(1, drawn - (k - 1));
              if (part <= 0) break;
              let x0 = At(name, p, k - 1, 0) + slip * 9 * (N(seed + p * 31 + k - 1, 51) - .5), y0 = At(name, p, k - 1, 1) + slip * 9 * (N(seed + p * 31 + k - 1, 52) - .5);
              let x1 = At(name, p, k, 0) + slip * 9 * (N(seed + p * 31 + k, 51) - .5), y1 = At(name, p, k, 1) + slip * 9 * (N(seed + p * 31 + k, 52) - .5);
              L(x + x0 * s, y - y0 * s, x + Mid(x0, x1, part) * s, y - Mid(y0, y1, part) * s, width, c, a);
          }
      }
  }

  /** A symbol as a constellation: faint lines and a star at every corner. */
  function Stars(name, x, y, s, c, t, a)
  {
      Symbol(name, x, y, s, .8, c, .45 * a, 1, 0, 0);
      let count = Strokes(name);
      for (let p = 0; p < count; p++)
      {
          let corners = Corners(name, p);
          for (let k = 0; k < corners; k++)
          {
              let px = x + At(name, p, k, 0) * s, py = y - At(name, p, k, 1) * s, shine = .75 + .25 * Sin(t * 2 + k * 1.7 + p);
              G(px, py, 5, c, .5 * a * shine);
              D(px, py, 1.3, Ivory, a * shine);
          }
      }
  }

  /** A light with a short tail on its way from one place to another; "bend" lifts the way in the middle. */
  function Mote(x0, y0, x1, y1, bend, v, r, c, a)
  {
      if (v <= 0 || v >= 1) return;
      for (let k = 7; k >= 0; k--)
      {
          let w = v - k * .022;
          if (w <= 0) continue;
          let x = Mid(x0, x1, w), y = Mid(y0, y1, w) - bend * 4 * w * (1 - w);
          if (k === 0) { G(x, y, r * 4.5, c, .7 * a); D(x, y, r, Ivory, a); }
          else D(x, y, r * (1 - k * .11), c, a * (.5 - k * .06));
      }
  }

  function Way(x0, y0, x1, y1, bend, width, c, a)
  {
      for (let k = 0; k < 20; k++)
      {
          let v = k / 20, w = (k + 1) / 20;
          L(Mid(x0, x1, v), Mid(y0, y1, v) - bend * 4 * v * (1 - v), Mid(x0, x1, w), Mid(y0, y1, w) - bend * 4 * w * (1 - w), width, c, a);
      }
  }

  /** A small window with a few lines in it. */
  function Window(x, y, w, h, lines, a)
  {
      Q(x, y, w, h, 4, Panel0, .95 * a); O(x, y, w, h, 4, Edge0, .9 * a);
      for (let k = 0; k < lines; k++) Q(x + 5, y + 6 + k * 6, (w - 10) * (k === 0 ? .55 : .65 + .35 * N(k, 77)), 2, 1, k === 0 ? Ivory : Gray, (k === 0 ? .9 : .5) * a);
  }

  function Sky(count, seed, t, a)
  {
      for (let k = 0; k < count; k++)
          D((N(k, seed) - .5) * 152, (N(k, seed + 1) - .5) * 88, .5 + .6 * N(k, seed + 2), Ivory, a * (.3 + .25 * Sin(t * (.6 + N(k, seed + 3)) + k)));
  }

  function Key(label, y, glow)
  {
      Q(-46, y - 12, 92, 24, 11, Mix(Button0, Button1, glow), 1); O(-46, y - 12, 92, 24, 11, Mix(Edge0, Aqua, glow), 1);
      W(label, 0, y, 14, Mix(Ivory, White, glow), 1);
  }

  // ---------------------------------------------------------------- controls

  function Turn(t)
  {
      let swing = Sin(t * .9), turn = swing * 1.1;
      for (let half = 0; half < 2; half++)
      {
          // First what lies behind the Mind, then what lies in front of it.
          for (let k = 0; k < 6; k++)
          {
              let at = k * 1.0472 + turn, deep = Sin(at);
              if ((half === 0) !== (deep < 0)) continue;
              Bubble(Cos(at) * 56, deep * 17 - 4, 7.5 + deep * 2.2, 30 + k * 55, 4, t, .75 + .25 * deep, 0, 1);
          }
          if (half === 0) Core(0, -4, 9, t, 1);
      }
      Pointer(-swing * 30, 24, 0, 1);
      L(-swing * 30 - 13, 32, -swing * 30 - 7, 32, 1.4, Aqua, .7); L(-swing * 30 + 13, 32, -swing * 30 + 19, 32, 1.4, Aqua, .7);
  }

  function Zoom(t)
  {
      let near = .5 - .5 * Cos(t * .9), s = .55 + 1.05 * near;
      for (let k = 0; k < 5; k++) Bubble(-14 + Cos(k * 1.2566 + .5) * 34 * s, Sin(k * 1.2566 + .5) * 24 * s, 6.5 * s, 40 + k * 60, 4, t, 1, 0, 1);
      Core(-14, 0, 8 * s, t, 1);
      if (Touch())
      {
          let apart = 7 + 14 * near;
          Pointer(-14 - apart, apart * .7, 0, 1); Pointer(-14 + apart, -apart * .7, 0, 1);
          return;
      }
      // The mouse with its wheel: its notches run along.
      Q(51, -17, 20, 34, 10, Panel0, .95); O(51, -17, 20, 34, 10, Ivory, .8);
      Q(58.5, -10, 5, 12, 2.5, Button1, 1);
      for (let k = 0; k < 3; k++) { let v = Frac(near * 3 + k / 3); L(59.5, 1 - v * 10, 62.5, 1 - v * 10, 1, Aqua, Sin(v * 3.1416)); }
  }

  function Choose(t)
  {
      let p = Frac(t / 7) * 7, open = Span(p, 1.5, 5.3, .5);
      let there = Ramp(p, 0, 1.2) - Ramp(p, 3, 4.6);
      Bubble(-38, -4, 19, 200, 7, t, 1, 0, 1);
      R(-38, -4, 23, 1.3, Aqua, open);
      Bubble(0, -34, 7, 320, 3, t, .6, 0, 1);
      Window(20 + 8 * (1 - open), -34, 50, 60, 8, open);
      Pointer(Mid(4, -34, there), Mid(28, 0, there), p < 3 ? (p - 1.2) / .7 : (p - 4.7) / .7, 1);
  }

  function Hover(t)
  {
      let p = Frac(t / 6) * 6, there = Ramp(p, .3, 1.5) - Ramp(p, 4.4, 5.7), card = Span(p, 1.4, 4.7, .4);
      Bubble(-36, 0, 17, 45, 6, t, 1, 0, 1);
      Q(-8, -32, 78, 50, 6, Panel0, .95 * card); O(-8, -32, 78, 50, 6, Edge0, card);
      D(1, -23, 2.6, Gold, card);
      Q(8, -25, 34, 3, 1.5, Ivory, .9 * card); Q(8, -16, 52, 2, 1, Gray, .6 * card); Q(8, -9, 44, 2, 1, Gray, .6 * card);
      Q(8, 1, 54, 2, 1, Edge0, card); Q(8, 1, 31, 2, 1, Aqua, card); Q(8, 8, 38, 2, 1, Gold, .7 * card);
      Pointer(Mid(-4, -32, there), Mid(34, 4, there), 0, 1);
  }

  function Speed(t)
  {
      // Slow, faster, and with a click on the number back to normal.
      let p = Frac(t / 8) * 8, knob = .42 - .3 * Ramp(p, .5, 1.8) + .72 * Ramp(p, 2.4, 4.6) - .42 * Ramp(p, 6.2, 6.5);
      // The way so far is the area under the pace, so nothing jumps while the pace changes.
      let way = p + 1.6 * Ramp(p, 2.4, 6.4) * 4;
      Core(0, -16, 7, t, 1);
      for (let k = 0; k < 3; k++) { let at = way * .4363 + k * 2.0944; Bubble(Cos(at) * 46, -16 + Sin(at) * 17, 6.5, 30 + k * 110, 3, t, 1, 0, 1); }
      Q(-60, 27, 80, 4, 2, Edge0, 1); Q(-60, 27, 80 * knob, 4, 2, Aqua, 1);
      L(-60 + 80 * .42, 23, -60 + 80 * .42, 35, 1.5, Gray, .9);
      D(-60 + 80 * knob, 29, 6.5, White, 1); D(-60 + 80 * knob, 29, 4, Aqua, 1);
      let click = Span(p, 5.7, 6.9, .3);
      let pace = Exp((knob - .42) * 5.3) + .001;
      W(Whole(pace) + "." + Whole(Floor(pace * 10) % 10) + "×", 48, 29, 15, Mix(Aqua, White, click), 1);
      if (p > 5) Pointer(Mid(70, 52, Ramp(p, 5, 6)), Mid(40, 32, Ramp(p, 5, 6)), (p - 6.1) / .7, Span(p, 5, 7.7, .3));
  }

  function Mindset(t)
  {
      let p = Frac(t / 12) * 12, set = -.5 + 1.05 * Ramp(p, 1, 3.4) - 1.05 * Ramp(p, 9.6, 11.6);
      let now = set + .2 * Sin(t * 1.3) + .11 * Sin(t * 2.9 + 1);
      let shell = now > 0 ? Mix(Neutral, Good, now * 1.4) : Mix(Neutral, Bad, -now * 1.4);
      G(0, -14, 40, shell, .5); D(0, -14, 20, shell, .16); R(0, -14, 20, 2, shell, .9);
      for (let k = 0; k < 6; k++) { let at = k * 1.05 + t * .7; D(Cos(at) * 11, -14 + Sin(at) * (6 + k), 1.3, Ivory, .9); }
      Q(-56, 26, 112, 7, 3, Edge0, 1);
      let end = 56 * now;
      Q(Min(0, end), 26, Abs(end), 7, 0, shell, 1);
      L(0, 23, 0, 36, 1.5, Gray, 1);
      R(56 * set, 29.5, 6.5, 2.6, White, 1);
      L(end, 20, end, 39, 2, White, 1);
  }

  function Overview(t)
  {
      let p = Frac(t / 10) * 10, wide = Ramp(p, 1, 3) - Ramp(p, 8.8, 10), far = Ramp(p, 4.6, 7) - Ramp(p, 8.8, 10);
      let s = 1.9 - 1.05 * wide - .72 * far;
      for (let k = 0; k < 34; k++)
      {
          let turn = k * .5 + t * .05, reach = (70 + k * 9.5) * (s + .16) * .52;
          Far(Cos(turn) * reach, -9 + Sin(turn) * reach * .5, .9 + .8 * N(k, 31), 190 + 90 * N(k, 32), far);
      }
      for (let k = 0; k < 7; k++) { let at = k * .8976 + t * .12; Bubble(Cos(at) * 46 * s, -9 + Sin(at) * 24 * s, 6.5 * s, 30 + k * 48, s > .4 ? 3 : 0, t, 1, 0, 1); }
      Core(0, -9, 8 * s, t, 1);
      Key(far > .02 || p > 3.6 && p < 9 ? X("Unendlichkeit", "Infinity") : X("Übersicht", "Overview"), 33, Max(Span(p, .5, 1.6, .4), Span(p, 4.1, 5.2, .4)));
  }

  function Tour(t)
  {
      let p = Frac(t / 9) * 3;
      let leg = Floor(p);
      let v = Ramp(p - leg, .35, 1), from = leg * 2.0944 - 2.3, at = from + 2.0944 * v;
      for (let k = 0; k < 3; k++) Bubble(Cos(k * 2.0944 - 2.3) * 48, Sin(k * 2.0944 - 2.3) * 27, 11, 40 + k * 100, 5, t, 1, 0, 1);
      Core(0, 0, 7, t, .9);
      for (let k = 1; k < 22; k++) D(Cos(at - k * .085) * 48, Sin(at - k * .085) * 27, 1, Aqua, .5 * (1 - k / 22));
      // The corners of a viewfinder glide from one reality to the next.
      let x = Cos(at) * 48, y = Sin(at) * 27, w = 17, h = 15;
      for (let sx = -1; sx <= 1; sx += 2) for (let sy = -1; sy <= 1; sy += 2)
      {
          L(x + sx * w, y + sy * h, x + sx * (w - 6), y + sy * h, 1.5, Aqua, .95);
          L(x + sx * w, y + sy * h, x + sx * w, y + sy * (h - 6), 1.5, Aqua, .95);
      }
  }

  function Hide(t)
  {
      let p = Frac(t / 8) * 8, shown = 1 - Span(p, 1.6, 6.6, 1);
      Sky(18, 60, t, .8);
      Core(0, -2, 9, t, 1);
      for (let k = 0; k < 4; k++) { let at = k * 1.5708 + t * .2; Bubble(Cos(at) * 34, -2 + Sin(at) * 19, 6.5, 60 + k * 80, 3, t, 1, 0, 1); }
      Window(-74, -42, 32, 26, 3, shown); Window(-74, -12, 32, 54, 7, shown); Window(42, -42, 32, 50, 7, shown); Window(30, 18, 44, 24, 3, shown);
      // The way back: the small eye at the top right.
      let eye = Span(p, 5, 7, .5);
      A(62, -29, 9, 1.3, 215, 325, Aqua, eye); A(62, -39.5, 9, 1.3, 35, 145, Aqua, eye); D(62, -34.3, 2.2, Aqua, eye);
  }

  function ThesesAndProof(t)
  {
      let p = Frac(t / 10) * 10, words = Span(p, 0, 5, .8), proof = Span(p, 5, 10, .8);
      for (let k = 0; k < 9; k++)
      {
          // Every letter hovers first and then falls into its place.
          let fall = Ramp(p, .3 + k * .12, 1.6 + k * .12), wide = 6 + 5 * N(k, 41);
          Q(-52 + (k % 5) * 21 + (1 - fall) * 26 * (N(k, 42) - .5), -31 + (k < 5 ? 0 : 9) + (1 - fall) * 20 * (N(k, 43) - .5), wide + 6, 2.6, 1.3, Ivory, words * (.3 + .6 * fall));
      }
      Core(26, 16, 6, t, words); Bubble(-26, 16, 11, 205, 5, t, words, 0, 1);
      Way(-14, 16, 18, 16, 0, 1, Blue, .4 * words); Mote(-14, 16, 18, 16, 0, Frac(t * .45), 1.5, Gold, words);
      let before = 0, beforeY = 0;
      for (let k = 0; k <= 90; k++)
      {
          let at = k * .06981, r = 26 + 8 * Sin(at * 3 + t * .8) + 5 * Sin(at * 5 - t * .6), x = Cos(at) * r * 1.4, y = Sin(at) * r;
          if (k > 0) L(before, beforeY, x, y, 1.4, H(190 + 60 * Sin(at + t * .4), .45, 1), .85 * proof);
          before = x; beforeY = y;
      }
      for (let k = 0; k < 5; k++) { let at = t * .5 + k * 1.2566; G(Cos(at) * 15, Sin(at) * 10, 9, Violet, .7 * proof); D(Cos(at) * 15, Sin(at) * 10, 1.8, Ivory, proof); }
  }

  // ---------------------------------------------------------------- the Mind and its realities

  function Birth(t)
  {
      let p = Frac(t / 10) * 10, burst = Ramp(p, 1.8, 3.2), gone = 1 - Ramp(p, 9.3, 10);
      Sky(26, 64, t, .9);
      G(0, 0, 4 + 9 * Ramp(p, .2, 1.8), White, (1 - burst) * gone);
      D(0, 0, .6 + 2 * Ramp(p, .2, 1.8), White, gone);
      G(0, 0, 90 * burst + 1, Warm, .95 * burst * (1 - Ramp(p, 2.6, 4.8)));
      let shell = Ramp(p, 1.9, 5.4);
      for (let k = 0; k < 60; k++)
      {
          let at = N(k, 45) * 6.283, r = shell * (34 + 44 * N(k, 46));
          D(Cos(at) * r * 1.25, Sin(at) * r, 1.2, H(20 + 200 * N(k, 47), .4, 1), (1 - Ramp(p, 3, 5.6)) * burst);
      }
      R(0, 0, 70 * shell + 1, 1.5, Blue, .6 * burst * (1 - Ramp(p, 3, 5)));
      Core(0, 0, 10 * Ramp(p, 2.4, 4.4), t, Ramp(p, 2.4, 4) * gone);
      for (let k = 0; k < 5; k++)
      {
          let come = Ramp(p, 4.8 + k * .7, 5.9 + k * .7), at = k * 1.2566 + .3 + t * .1;
          Bubble(Cos(at) * 50 * come, Sin(at) * 28 * come, 7.5 * come, 205 + k * 65, 3, t, come * gone, 0, 1);
      }
  }

  function TheMind(t)
  {
      Sky(16, 68, t, .7);
      Core(0, 0, 18, t, 1);
      let wave = Frac(t / 5);
      R(0, 0, 20 + 40 * wave, 1.4, Gold, .5 * (1 - wave) * Ramp(wave, 0, .1));
  }

  function OneReality(t)
  {
      Bubble(-33, 0, 29, 200, 14, t, 1, 0, 1);
      // Next to it a world with other laws: the same points fall quickly and jump back.
      G(41, 0, 40, H(30, .5, 1), .16); D(41, 0, 25, H(30, .55, .55), .22); R(41, 0, 25, 1.1, H(30, .35, 1), .62); A(41, 0, 21, 1.3, 212, 255, Ivory, .4);
      for (let k = 0; k < 7; k++)
      {
          let x = (k - 3) * 6, floor = Sqrt(480 - x * x), v = Frac(t * (.75 + .3 * N(k, 48)) + N(k, 49)), y = floor - 4 * v * (1 - v) * (22 + 10 * N(k, 50));
          G(41 + x, y, 4.5, H(30, .5, 1), .4); D(41 + x, y, 1.4, H(30, .2, 1), 1);
      }
  }

  function Thread(t)
  {
      Core(-50, 6, 10, t, 1);
      Way(-39, 5, 24, -2, 9, 1.1, H(190, .4, 1), .4);
      let p = Frac(t / 2.4);
      Mote(-39, 5, 24, -2, 9, p * 1.4, 1.8, Gold, 1);
      let hit = Span(p, .7, 1, .12);
      G(44, -4, 40, H(190, .5, 1), .35 * hit);
      Bubble(44, -4, 20, 190, 7, t, 1, 0, 1);
      W(X("Zyklus ", "Cycle ") + Whole(12 + Floor(t / 2.4 + .28) % 60), 44, 31, 13, Mix(Gray, Ivory, hit), 1);
  }

  function LifeRing(t)
  {
      let p = Frac(t / 9), life = Min(1, p * 1.12), a = 1 - Ramp(p, .95, 1);
      Bubble(0, 0, 25, 150, Floor(3 + life * 9), t, 1, 0, 1);
      R(0, 0, 33, 1, Gray, .3);
      A(0, 0, 33, 2.6, -90, -90 + 360 * life, Gold, .95 * a);
      for (let k = 0; k < 5; k++)
      {
          let at = -1.5708 + k * 1.2566;
          L(Cos(at) * 30, Sin(at) * 30, Cos(at) * 37, Sin(at) * 37, 1.5, life * 5 >= k ? Ivory : Gray, .9);
      }
      let end = -1.5708 + 6.2832 * life;
      G(Cos(end) * 33, Sin(end) * 33, 8, Gold, .9 * a); D(Cos(end) * 33, Sin(end) * 33, 2, Ivory, a);
  }

  function Seed(t)
  {
      let p = Frac(t / 10), grown = Ramp(p, .05, .85), a = 1 - Ramp(p, .94, 1);
      Bubble(0, 0, 36, 260, 0, t, 1, 0, 1);
      G(0, 0, 8 + 22 * grown, Gold, (.5 + .4 * grown) * a); D(0, 0, 1.4 + 3.6 * grown, Core1, a);
      for (let k = 0; k < 16; k++)
      {
          // A new point appears at the light and drifts out among the others.
          let born = k / 17 * .85, out0 = Ramp(p, born, born + .1), at = N(k, 15) * 6.283 + t * (.3 + .4 * N(k, 16)), r = (12 + 19 * N(k, 17)) * out0;
          G(Cos(at) * r, Sin(at) * r, 5, H(260, .5, 1), .4 * out0 * a); D(Cos(at) * r, Sin(at) * r, 1.5, H(260, .2, 1), out0 * a);
      }
  }

  function Shell(t)
  {
      let mood = Sin(t * .7);
      for (let k = 0; k < 2; k++)
      {
          let m = k === 0 ? mood : -mood, x = k === 0 ? -36 : 36;
          let c = m > 0 ? Mix(Neutral, Good, m) : Mix(Neutral, Bad, -m);
          G(x, 0, 48, c, .5 * Abs(m) + .08); D(x, 0, 25, c, .15); R(x, 0, 24, 3, c, .3); R(x, 0, 25, 1.4, c, .95);
          for (let j = 0; j < 8; j++) { let at = N(j, 18) * 6.283 + t * (.4 + .6 * N(j, 19)), r = 6 + 14 * N(j, 20); D(x + Cos(at) * r, Sin(at) * r, 1.4, Mix(Ivory, c, .4), .95); }
      }
  }

  function Street(t)
  {
      Bubble(0, 0, 32, 215, 8, t, 1, 0, .8);
      for (let k = 0; k < 13; k++)
      {
          let x = (k - 6) * 4.5, v = Frac(t * .9 + N(k, 22)), high = Sqrt(Max(0, 860 - x * x)), y = Mid(-high, high - 7, v);
          L(x, y, x - 1.3, y + 7, 1.2, Blue, .75 * Sin(v * 3.1416));
      }
  }

  function Prison(t)
  {
      Bubble(0, 0, 32, 30, 9, t, 1, 0, .8);
      for (let k = -3; k <= 3; k++) { let high = Sqrt(960 - k * k * 68); L(k * 8.3, -high, k * 8.3, high, 2.2, Gray, .9); }
  }

  function Power(t)
  {
      Bubble(0, 8, 29, 280, 12, t, 1, 0, 1);
      let up = -30 + Sin(t * 1.3);
      G(0, up, 26, Good, .5);
      V(-15, up + 8, -15, up - 8, -6, up + 8, Good, .95); V(-9, up + 8, 0, up - 13, 9, up + 8, Good, .95); V(6, up + 8, 15, up - 8, 15, up + 8, Good, .95);
      Q(-15, up + 7, 30, 4, 1, Good, 1);
  }

  function Alien(t)
  {
      Bubble(-34, 0, 25, 285, 8, t, 1, 0, 1);
      for (let k = 0; k < 2; k++) { let lean = Cos(t * (.8 + k * .5) + k); Oval(-34, 0, 32, Max(2, 13 * Abs(lean)), k * 70 + 25, 1.1, Violet, .6); }
      for (let k = 0; k < 10; k++)
      {
          // Signs that nobody can read, each one of its own.
          let x = 14 + (k % 5) * 13, y = k < 5 ? -13 : 11, a = .55 + .45 * Sin(t * 1.4 + k * 1.3);
          let kind = (k * 3 + (k < 5 ? 0 : 1)) % 5;
          if (kind === 0) { R(x, y, 4.5, 1.3, Violet, a); L(x, y - 8, x, y + 1, 1.3, Violet, a); }
          else if (kind === 1) { L(x - 4, y + 5, x, y - 6, 1.3, Violet, a); L(x, y - 6, x + 4, y + 5, 1.3, Violet, a); D(x, y + 1, 1.3, Violet, a); }
          else if (kind === 2) { A(x, y - 2, 4.5, 1.3, 180, 360, Violet, a); L(x - 4.5, y + 5, x + 4.5, y + 5, 1.3, Violet, a); }
          else if (kind === 3) { L(x - 4, y - 5, x + 4, y - 5, 1.3, Violet, a); L(x + 4, y - 5, x - 4, y + 5, 1.3, Violet, a); L(x - 1, y + 5, x + 4, y + 5, 1.3, Violet, a); }
          else { L(x, y - 6, x, y + 6, 1.3, Violet, a); A(x, y, 4.5, 1.3, 300, 420, Violet, a); }
      }
  }

  function Mine(t)
  {
      let p = Frac(t / 8), chosen = Span(p, .42, .95, .06), press = Ramp(p, .4, .5);
      Bubble(-34, 0, 23, 200, 8, t, 1, 0, 1);
      Oval(-34, 0, 33, 11, 14 + 8 * Sin(t * .4), 1.6, Blue, 1);
      Bubble(42, 0, 19, 30, 7, t, 1, 0, 1);
      Oval(42, 0, 30, 10, 0, 1.5, White, chosen);
      Pointer(Mid(72, 47, Ramp(p, .15, .36)), Mid(38, 6, Ramp(p, .15, .36)), press, Span(p, .08, .72, .08));
  }

  function Addiction(t)
  {
      Bubble(0, 0, 32, 300, 6, t, 1, 0, .8);
      let ox = 0, oy = 0;
      for (let k = 1; k <= 40; k++)
      {
          let u = k / 40, w = u * 10 - t * 2.4, x = Cos(w) * u * 26, y = Sin(w) * u * 26;
          L(ox, oy, x, y, 1.5, H(300 + u * 120, .6, 1), .8); ox = x; oy = y;
      }
  }

  function Criminal(t)
  {
      Bubble(0, 0, 32, 215, 9, t, 1, 0, .8);
      let at = t * 1.3, x = Cos(at) * 32, y = -10 + Sin(at) * 9;
      let c = Frac(t * 1.25) < .5 ? Bad : H(218, .65, 1);
      G(x, y, 20, c, 1); D(x, y, 2.8, c, 1);
  }

  function Seclusion(t)
  {
      Bubble(0, 0, 32, 235, 8, t * .4, 1, 0, .8);
      D(0, 0, 20 + 1.2 * Sin(t * .7), Ivory, .2); G(0, 0, 37, Ivory, .4); Oval(0, 0, 21, 8, t * 6, 1.2, Ivory, .6);
  }

  function Eclipse(t)
  {
      let p = Frac(t / 9), x = Mid(-92, 92, p), near = Max(0, 1 - Abs(x) / 46), dark = Ramp(near, .1, .8);
      Core(0, 0, 24, t, 1);
      G(x, 3, 44, Good, .9 * dark);
      D(x, 3, 19, Night0, .93 * dark); Bubble(x, 3, 19, 215, 7, t, 1 - .55 * dark, 0, 1 - .4 * dark);
      R(x, 3, 19.5, 1.8, Gold, dark);
  }

  function Unison(t)
  {
      // First light runs along all threads, then everything breathes together.
      let p = Frac(t / 12), all = Span(p, .36, 1, .1), beat = all * (.5 - .5 * Cos((p - .36) * 12 * 2.2));
      G(0, 0, 70, Warm, .5 * beat);
      for (let k = 0; k < 5; k++)
      {
          let turn = k * 1.2566 + .5, x = Cos(turn) * 56, y = Sin(turn) * 31, run = Ramp(p, .02 + k * .03, .26 + k * .03);
          L(0, 0, x, y, 1, H(k * 72, .4, 1), .25 + .5 * beat);
          Mote(0, 0, x, y, 0, run, 1.7, H(k * 72, .4, 1), 1);
          Bubble(x, y, 10.5 * (1 + .13 * beat), k * 72, 4, t, 1, 0, 1);
      }
      Core(0, 0, 11 * (1 + .16 * beat), t, 1);
  }

  function Music(t)
  {
      // Two beats a second and a half: rings run outwards, the realities hop by turns.
      let beats = t / .75, step = Frac(beats), kick = Exp(-step * 4);
      let odd = Floor(beats) % 2;
      for (let k = 0; k < 3; k++)
      {
          let u = (step + k) / 3;
          R(0, 4, 12 + 58 * u, 1.3, H(Floor(beats - k) * 47 % 360, .45, 1), .5 * (1 - u) * (1 - u));
      }
      Core(0, 4, 10 * (1 + .18 * kick), t, 1);
      for (let k = 0; k < 4; k++)
      {
          let x = -57 + k * 38 + Sin((beats + k) * 3.1416) * 3, hop = k % 2 === odd ? Sin(3.1416 * step) * 13 : 0;
          if (k === 1 || k === 2) x = x * 1.75;
          Bubble(x, (k === 0 || k === 3 ? 8 : -12) - hop, 10 * (1 + .1 * kick), k * 85, 4, t, 1, 0, 1);
      }
      // A pair of notes.
      let nx = 0, ny = -29 - 3 * kick;
      L(nx - 4, ny + 6, nx - 4, ny - 6, 1.6, Aqua, .95);
      L(nx + 5, ny + 4, nx + 5, ny - 8, 1.6, Aqua, .95);
      L(nx - 4, ny - 6, nx + 5, ny - 8, 2.2, Aqua, .95);
      D(nx - 6, ny + 6, 2.6, Aqua, .95);
      D(nx + 3, ny + 4, 2.6, Aqua, .95);
  }

  function Listen(t)
  {
      // A loudspeaker on the left, its sound runs to the Mind, and the world moves along.
      let beats = t / .75, step = Frac(beats), kick = Exp(-step * 4);
      let odd = Floor(beats) % 2;
      Q(-71, -29, 30, 54, 5, Panel0, .95); O(-71, -29, 30, 54, 5, Edge0, 1);
      R(-56, 6, 9 + 1.5 * kick, 1.8, Aqua, .95);
      D(-56, 6, 3.5 + kick, Aqua, .9);
      D(-56, -15, 3, Aqua, .8);
      for (let k = 0; k < 3; k++)
      {
          let u = Frac(beats * .5 + k / 3);
          A(-56, 4, 24 + 34 * u, 1.6, -26, 26, Aqua, .8 * Sin(3.1416 * u));
      }
      Core(20, 0, 10 * (1 + .18 * kick), t, 1);
      for (let k = 0; k < 3; k++)
      {
          let hop = k % 2 === odd ? Sin(3.1416 * step) * 12 : 0;
          Bubble(k === 0 ? 0 : k === 1 ? 42 : 62, (k === 0 ? 30 : k === 1 ? 24 : -4) - hop, 9 * (1 + .1 * kick), 40 + k * 95, 4, t, 1, 0, 1);
      }
  }

  function Rare(t)
  {
      Sky(14, 72, t, .7);
      Oval(0, 0, 41, 12, 18 + 5 * Sin(t * .5), 1.3, Good, .9); Oval(0, 0, 41, 12, -24 + 5 * Sin(t * .4 + 2), 1.3, Good, .7);
      Bubble(0, 0, 25, 48, 10, -t, 1, 0, 1);
      for (let k = 0; k < 2; k++) { let at = t * (k === 0 ? .8 : -.6) + k * 2, lean = (k === 0 ? 18 + 5 * Sin(t * .5) : -24 + 5 * Sin(t * .4 + 2)) * .01745, x = Cos(at) * 41, y = Sin(at) * 12; G(x * Cos(lean) - y * Sin(lean), x * Sin(lean) + y * Cos(lean), 7, Good, .9); }
  }

  // ---------------------------------------------------------------- within a life

  function Sparks(t)
  {
      for (let k = 0; k < 2; k++)
      {
          let x = k === 0 ? -36 : 36, p = Frac(t / 3.6 + k * .5);
          let c = k === 0 ? Good : Bad;
          Bubble(x, 4, 21, k === 0 ? 45 : 355, 6, t, 1, 0, 1);
          let a = (1 - Ramp(p, .3, .8)) * Ramp(p, 0, .05);
          R(x, 4, 8 + 28 * p, 1.4, c, .7 * a);
          for (let j = 0; j < 14; j++)
          {
              let at = j * .4488 + N(j, 23), r = (12 + 26 * N(j, 24)) * Sqrt(p * 1.2), y = 4 + Sin(at) * r + 16 * p * p;
              G(x + Cos(at) * r, y, 5, c, .7 * a); D(x + Cos(at) * r, y, 1.5, Mix(c, White, .4), a);
          }
          W(k === 0 ? "+" : "−", x, -28 - 9 * p, 18, c, a);
      }
  }

  function Ages(t)
  {
      // The same kite, drawn by a baby, a child, a young person and a grown-up.
      let p = Frac(t / 12) * 4;
      let age = Floor(p);
      let v = p - age, slip = age === 0 ? 1.15 : age === 1 ? .5 : age === 2 ? .17 : 0;
      Symbol("kite", -34, -4, 3.3, 1.7, Mix(Gold, Aqua, age / 3), 1 - Ramp(v, .92, 1), Ramp(v, .02, .5) * (age === 0 ? .7 : 1), slip, 5);
      let word = age === 0 ? X("„dadada“", "“dadada”") : age === 1 ? X("„Drachen da!“", "“Kite up!”") : age === 2 ? X("„Er fliegt!“", "“It flies!”") : X("„Er schwebt.“", "“It soars.”");
      W(word, 36, -6, 13, Ivory, Span(v, .1, 1, .1));
      for (let k = 0; k < 4; k++) D(21 + k * 10, 14, k === age ? 3 : 1.8, k <= age ? Gold : Gray, k <= age ? 1 : .5);
  }

  function Figure(t)
  {
      let p = Frac(t / 8), form = Span(p, .2, .8, .16);
      Bubble(0, 0, 39, 195, 0, t, 1, 0, 1);
      G(0, 0, 36, Gold, .3 * form);
      let count = Strokes("bird"), n = 0;
      for (let s = 0; s < count; s++)
      {
          let corners = Corners("bird", s);
          for (let k = 0; k < corners * 2 - 1; k++)
          {
              let j = Floor(k / 2), j1 = k % 2 === 1 && j < corners - 1 ? j + 1 : j;
              let px = (At("bird", s, j, 0) + At("bird", s, j1, 0)) * 1.4, py = -(At("bird", s, j, 1) + At("bird", s, j1, 1)) * 1.4;
              let at = N(n, 25) * 6.283 + t * (.4 + .5 * N(n, 26)), r = 6 + 27 * N(n, 27), x = Mid(Cos(at) * r, px, form), y = Mid(Sin(at) * r, py, form);
              G(x, y, 5.5, H(195 - 150 * form, .5, 1), .5); D(x, y, 1.6, Ivory, 1);
              n++;
          }
      }
  }

  function Echo(t)
  {
      let p = Frac(t / 5), v = Ramp(p, .08, .6), lit = Span(p, .55, 1, .15);
      let ox = 0, oy = 0;
      for (let k = 0; k <= 46; k++)
      {
          let w = k / 46, near = Exp(-70 * (w - v) * (w - v)) * Span(p, .03, .7, .1), x = Mid(-32, 32, w), y = Sin(w * 25 - t * 5) * (2 + 11 * near) * Sin(w * 3.1416);
          if (k > 0) L(ox, oy, x, y, 1.1 + near * 1.4, Wave, .22 + .75 * near);
          ox = x; oy = y;
      }
      Bubble(-52, 0, 19, 200, 6, t, 1, 0, 1); Bubble(52, 0, 19, 320, 6, t, 1, 0, 1);
      G(52, 0, 38, Wave, .6 * lit); R(52, 0, 21 + 10 * Ramp(p, .55, 1), 1.4, Wave, .8 * lit * (1 - Ramp(p, .7, 1)));
  }

  function Thought(t)
  {
      // The lying eight circles at the edge; when the premonition comes true it opens into a ring and flashes.
      let p = Frac(t / 8), true0 = Ramp(p, .66, .72), gone = Ramp(p, .7, .9), at = -2.6 + Min(p, .7) * 9, a = Ramp(p, 0, .06) * (1 - gone), open = 26 * gone;
      Bubble(0, 0, 31, 320, 9, t, 1, 0, 1);
      let x = Cos(at) * 28, y = Sin(at) * 28, ox = 0, oy = 0;
      G(x, y, 26, Wave, .75 * a);
      for (let k = 0; k <= 32; k++)
      {
          let w = k * .19635, nx = x + 11 * Sin(w) + open * Cos(w), ny = y - 6.4 * Sin(2 * w) - open * Sin(w);
          if (k > 0) L(ox, oy, nx, ny, 1.5, Wave, a);
          ox = nx; oy = ny;
      }
      let flash = true0 * (1 - gone);
      G(Mid(x, 0, gone), Mid(y, 0, gone), 48, Ivory, .9 * flash); R(0, 0, 31 + 24 * gone, 1.6, Wave, .9 * flash);
  }

  function Phase(t)
  {
      let p = Frac(t / 9) * 3;
      let now = Floor(p);
      let v = p - now, flash = Span(v, 0, .45, .06), a = Span(v, .02, .72, .1);
      G(0, -9, 56, Aqua, .6 * flash); R(0, -9, 26 + 18 * Ramp(v, 0, .45), 1.5, Aqua, .7 * flash);
      Bubble(0, -9, 25, 165, 6 + now * 4, t, 1, 0, 1);
      W("→ " + (now === 0 ? X("Kindheit", "Childhood") : now === 1 ? X("Jugend", "Youth") : X("Erwachsenenalter", "Adulthood")), 0, 34 - 7 * Ramp(v, 0, .7), 14, Aqua, a);
  }

  function KnotOfPoints(t)
  {
      // Pulled together more and more, and loose again as soon as something good happens.
      let p = Frac(t / 9), tight = Ramp(p, .08, .5) * (1 - Ramp(p, .68, .84)), good = Span(p, .64, .9, .06);
      Bubble(0, 0, 34, 250, 0, t, 1, 0, 1);
      G(9, -6, 26, H(250, .55, 1), .75 * tight);
      for (let k = 0; k < 13; k++)
      {
          let turn = N(k, 9) * 6.283 + t * (.5 + .8 * N(k, 10)) * (k % 2 === 0 ? 1 : -1), far = 7 + 20 * N(k, 11);
          let x = Mid(Cos(turn) * far, 9 + Cos(turn) * 4.5, tight), y = Mid(Sin(turn) * far, -6 + Sin(turn) * 4.5, tight);
          G(x, y, 5, H(250, .5, 1), .4); D(x, y, 1.5, Ivory, .95);
      }
      G(0, 0, 60, Good, .4 * good); W("+", 46, 8 - 26 * Ramp(p, .64, .9), 18, Good, good);
      for (let k = 0; k < 3; k++) W("−", 46, 8 - 26 * Ramp(p, .08 + k * .13, .3 + k * .13), 18, Bad, Span(p, .08 + k * .13, .3 + k * .13, .06));
  }

  function Kin(t)
  {
      // The same thing happens to both, then light runs from both sides to the middle of the arc.
      let p = Frac(t / 7), a = Span(p, .26, .92, .1), run = Ramp(p, .3, .75), met = Span(p, .02, .5, .08);
      Bubble(-48, 14, 21, 200, 7, t, 1, 0, 1); Bubble(48, 14, 21, 130, 7, t + 3, 1, 0, 1);
      Symbol("umbrella", -48, 14, 1.25, 1.2, Ivory, met, 1, 0, 3); Symbol("umbrella", 48, 14, 1.25, 1.2, Ivory, Span(p, .1, .56, .08), 1, 0, 3);
      let c = H(165, .3, 1);
      Way(-44, -8, 44, -8, 25, 1.1, c, .35 * a);
      for (let side = -1; side <= 1; side += 2)
          for (let k = 0; k < 6; k++)
          {
              let w = .5 * Max(0, run - k * .05), x = side * (44 - 88 * w), y = -8 - 100 * w * (1 - w);
              G(x, y, 8 - k, c, .55 * a * (1 - k / 6)); if (k === 0) D(x, y, 1.7, Ivory, a);
          }
  }

  /** A quiet thread from one reality to another in its own colour. */
  function SoftThread(t, c, hue0, hue1)
  {
      let p = Frac(t / 5), v = Ramp(p, .05, .75), a = Span(p, 0, .95, .12), ox = 0, oy = 0;
      for (let j = 0; j <= 36; j++)
      {
          let w = j / 36, near = Max(0, 1 - Abs(w - v) * 4), x = Mid(-33, 33, w), y = 8 * Sin(w * 9 - t * 2.4) * Sin(w * 3.1416);
          if (j > 0) L(ox, oy, x, y, 1.2 + 1.2 * near, c, (.25 + .7 * near) * a);
          ox = x; oy = y;
      }
      G(52, 0, 38, c, .7 * Span(p, .6, 1, .15));
      Bubble(-52, 0, 20, hue0, 6, t, 1, 0, 1); Bubble(52, 0, 20, hue1, 6, t + 2, 1, 0, 1);
  }

  function Rebirth(t)
  {
      let p = Frac(t / 9), grow = Ramp(p, .22, .6), a = 1 - Ramp(p, .94, 1), glow = Span(p, .12, .55, .12), x = Mid(-42, 34, grow), r = 5 + 23 * grow;
      G(-42, 0, 60, H(280, .5, 1), .75 * glow);
      // The light of the old life arrives.
      Mote(-76, -44, -42, 0, 0, Ramp(p, 0, .13), 2.4, H(280, .4, 1), 1);
      Way(-42, 0, x, 0, 6 * grow, 1, H(200, .4, 1), .4 * grow * a);
      Core(-42, 0, 13, t, 1);
      Bubble(x, 0, r, 200, 7, t, a * Ramp(p, .2, .26), 0, 1); R(x, 0, r + 5, 1.2, Blue, .8 * a * grow);
      Symbol("heart", x, 0, 1.7, 1.4, Ivory, Span(p, .56, .86, .08), 1, 0, 3);
  }

  function Night(t)
  {
      let p = Frac(t / 9), dark = Ramp(p, .5, .515) * (1 - Ramp(p, .8, .98));
      Bubble(0, 0, 30, 25, 10, t, 1, 0, 1 - .78 * dark);
      for (let k = 0; k < 5; k++)
      {
          // One bad thing after the other, until it is too much.
          let q = p - .08 - k * .085, a = Span(q, 0, .16, .05);
          R(0, 0, 6 + 170 * Max(0, q), 1.4, Bad, .8 * a); W("−", 40 + 1.8 * k, 18 - k * 9, 15, Bad, Ramp(q, 0, .02) * (1 - Ramp(p, .5, .55)));
      }
      D(0, 0, 30, Night0, .55 * dark); R(0, 0, 30, 1.2, NightBlue, .5 * dark);
  }

  function Feedback(t)
  {
      Core(-50, 0, 11, t, 1);
      Way(26, 2, -38, 0, 14, 1, H(160, .4, 1), .25);
      for (let k = 0; k < 8; k++)
      {
          let v = Frac(t * .32 + k / 8), a = Sin(v * 3.1416);
          let x = Mid(26, -38, v), y = Mid(2, 0, v) - 14 * 4 * v * (1 - v) + 3 * Sin(k * 2.4);
          G(x, y, 7, H(160, .5, 1), .7 * a); D(x, y, 1.8, H(160, .2, 1), a);
      }
      let tone = Frac(t * .32 * 8);
      R(-50, 0, 13 + 12 * tone, 1.2, Gold, .55 * (1 - tone));
      Bubble(44, 3, 21, 160, 7, t * .5, 1, .5 + .5 * Sin(t * .4), .85);
  }

  function Sleep(t)
  {
      let breath = 1 + .045 * Sin(t * 1.2);
      Bubble(0, 4, 29 * breath, 228, 10, t * .2, 1, 1, .62 + .12 * Sin(t * 1.2));
      for (let k = 0; k < 3; k++)
      {
          let v = Frac(t * .22 + k / 3);
          W("z", 24 + 22 * v + 3 * Sin(v * 6), -12 - 26 * v, 15, NightBlue, Sin(v * 3.1416));
      }
  }

  function Dream(t)
  {
      let p = Frac(t / 7), a = Span(p, .08, .92, .22);
      Bubble(0, 0, 41 + Sin(t * 1.2), 232, 11, t * .2, 1, 1, .6);
      Stars(Floor(t / 7) % 2 === 0 ? "boat" : "tree", 0, -4, 2.7, Dreamy, t, a);
  }

  function Decision(t)
  {
      let p = Frac(t / 9) * 9, card = Span(p, 2, 5.6, .5), open = 1 - Ramp(p, 5, 5.6) + Ramp(p, 8.6, 9), late = Span(p, 6.6, 8.6, .5);
      Bubble(-40, 4, 21, 120, 7, t, 1, 0, 1);
      G(-40, 4, 44, Good, .6 * late); Star4(-40, 4, 26 * late, Good, .7 * late);
      Butterfly(-23, -17, 11, t, open);
      Q(0, -30, 72, 52, 7, Panel0, .96 * card); O(0, -30, 72, 52, 7, Edge0, card);
      Q(8, -22, 50, 2.4, 1.2, Ivory, .9 * card); Q(8, -14, 38, 2.4, 1.2, Ivory, .9 * card);
      let pick = Ramp(p, 4.2, 4.5);
      Q(7, -4, 27, 17, 7, Mix(Button0, Button1, pick), card); O(7, -4, 27, 17, 7, Mix(Edge0, Aqua, pick), card); Q(39, -4, 27, 17, 7, Button0, card); O(39, -4, 27, 17, 7, Edge0, card);
      Q(13, 3.5, 15, 2, 1, Ivory, card); Q(45, 3.5, 15, 2, 1, Ivory, card);
      let go = Ramp(p, .6, 1.8), on = Ramp(p, 3, 4.1);
      Pointer(Mid(Mid(20, -32, go), 22, on), Mid(Mid(38, 8, go), 6, on), (p - 4.3) / .7, 1 - Ramp(p, 5, 5.6));
      if (late > 0) W(X("Jahre später", "Years later"), 34, 6, 13, Good, late);
  }

  function Result(t)
  {
      let p = Frac(t / 7), shrink = Ramp(p, .36, .52), v = Ramp(p, .5, .76), glow = Span(p, .74, 1, .1);
      Core(-48, 0, 11 * (1 + .12 * glow), t, 1);
      R(-48, 0, 12 + 34 * Ramp(p, .75, 1), 1.5, Gold, .8 * glow * (1 - Ramp(p, .8, 1)));
      let grow = Ramp(p, 0, .08), r = 24 * grow * (1 - shrink);
      G(42, 0, 46, Good, .8 * Span(p, .28, .58, .1));
      Bubble(42, 0, r, 95, 9, t + 6 * shrink, 1 - shrink, 0, 1);
      A(42, 0, r + 5, 2, -90, -90 + 360 * Min(1, p / .34), Gold, .9 * (1 - shrink) * grow);
      for (let k = 0; k < 12; k++) { let at = k * .5236, far = 34 * Ramp(p, .48, .72); D(42 + Cos(at) * far, Sin(at) * far, 1.4, Good, Span(p, .48, .72, .06)); }
      if (v < 1 && p > .5) { G(Mid(42, -48, v), -12 * Sin(v * 3.1416), 15, Gold, 1); D(Mid(42, -48, v), -12 * Sin(v * 3.1416), 4, Core1, 1); }
  }

  function Bluescreen(t)
  {
      let p = Frac(t / 8), blue = Ramp(p, .34, .36), off = Ramp(p, .7, .78), back = 1 - Ramp(p, .96, 1);
      Core(-52, 0, 9, t, 1);
      // The thread tears: both ends draw back.
      let torn = Ramp(p, .36, .5);
      L(-41, 0, Mid(-9, -40, torn), 6 * torn, 1.1, Mix(Aqua, Gray, blue), .6 * (1 - .6 * torn)); L(Mid(-9, 12, torn), 6 * torn, 13, 0, 1.1, Mix(Aqua, Gray, blue), .6 * (1 - torn));
      Bubble(40, 0, 27, 205, 8, Min(p, .34) * 8, (1 - blue) * Ramp(p, 0, .06), 0, 1);
      let flat = 1 - off, a = blue * back * (1 - Ramp(p, .8, .9));
      if (flat > .04)
      {
          G(40, 0, 44 * flat + 4, Blue0, .5 * a);
          for (let k = -13; k < 13; k++)
          {
              // The disc, line by line: it goes out like an old tube, flat first.
              let y = (k + .5) * 2.08, w = Sqrt(Max(0, 729 - y * y)), shift = 2.5 * Max(0, Sin(t * 9 + k * 1.7) - .8) * 5;
              Q(40 - w + shift, (y - 1.1) * flat, 2 * w, Max(.6, 2.2 * flat), 0, Blue0, a * (k % 2 === 0 ? 1 : .82));
          }
          W(":(", 40, 0, 26, White, a * (1 - Ramp(p, .69, .72)));
      }
      else { L(40 - 27 * (1 - Ramp(p, .78, .86)), 0, 40 + 27 * (1 - Ramp(p, .78, .86)), 0, 1.6, White, a); }
  }

  // ---------------------------------------------------------------- signs

  function NewStar(t)
  {
      let p = Frac(t / 8) * 8, seen = Ramp(p, 4.2, 4.7) * (1 - Ramp(p, 7.4, 8)), press = Span(p, 3.6, 4.8, .3);
      Q(-46, -15, 92, 30, 14, Mix(Button0, Button1, press), 1); O(-46, -15, 92, 30, 14, Mix(Edge0, Aqua, press), 1);
      W(X("Das Buch", "The book"), 0, 0, 15, Ivory, 1);
      NewLight(37, -8, t, 1 - seen);
      Pointer(Mid(58, 14, Ramp(p, 2, 3.6)), Mid(36, 6, Ramp(p, 2, 3.6)), (p - 3.9) / .7, Span(p, 1.8, 6, .5));
  }

  function LogLine(y, mark, t, a)
  {
      let c = mark === "good" ? Good : mark === "bad" ? Bad : mark === "wave" ? Aqua : mark === "moon" ? NightBlue : mark === "sun" ? Morning : Aqua;
      if (mark === "moon") Moon(-58, y, 7, c, a);
      else if (mark === "sun") Sun(-58, y, 8, t, c, a);
      else if (mark === "ring") { R(-58, y, 5.6, 1.6, c, a); D(-58, y, 1.9, c, a); }
      else if (mark === "star") Star4(-58, y, 8, Good, a);
      else { G(-58, y, 9, c, .5 * a); D(-58, y, 3.7, c, a); }
  }

  function LogDots(t)
  {
      Q(-73, -40, 146, 80, 7, Panel0, .8); O(-73, -40, 146, 80, 7, Edge0, .9);
      for (let k = 0; k < 3; k++)
      {
          let y = -23 + k * 23, a = .55 + .45 * Span(Frac(t / 6 - k / 3), 0, .36, .1);
          LogLine(y, k === 0 ? "good" : k === 1 ? "bad" : "wave", t, a);
          W(k === 0 ? X("ein Fest im Garten", "a garden party") : k === 1 ? X("Zug verpasst", "missed the train") : X("ein ferner Gedanke", "a distant thought"), 9, y, 13, Ivory, a);
      }
  }

  function MoonSun(t)
  {
      let p = Frac(t / 8), day = Span(p, .5, 1, .1), dusk = 1 - day;
      Bubble(18, 0, 28, 205 + 25 * dusk, 9, t * .3, 1, dusk, .6 + .4 * day);
      G(-42, 0, 26, NightBlue, .4 * dusk); Moon(-42, 0, 16, NightBlue, dusk);
      G(-42, 0, 30, Morning, .5 * day); Sun(-42, 0, 18, t, Morning, day);
      for (let k = 0; k < 2; k++) { let v = Frac(t * .3 + k / 2); W("z", 48 + 14 * v, -14 - 20 * v, 14, NightBlue, Sin(v * 3.1416) * dusk); }
  }

  function SystemNote(t)
  {
      let p = Frac(t / 9) * 3;
      let k = Floor(p);
      let a = Span(p - k, 0, 1, .15), pulse = Frac(t / 3);
      R(0, -14, 13, 3, Aqua, 1); D(0, -14, 4.4, Aqua, 1);
      R(0, -14, 14 + 14 * pulse, 1.3, Aqua, .6 * (1 - pulse));
      W(k === 0 ? X("Rückmeldung an den Geist", "Feedback to the Mind") : k === 1 ? X("Neue Phase: Jugend", "New phase: youth") : X("Das Ergebnis ist gefunden", "The result is found"), 0, 27, 13, Ivory, a);
  }

  function RealityList(t)
  {
      Q(-73, -42, 146, 84, 7, Panel0, .8); O(-73, -42, 146, 84, 7, Edge0, .9);
      let chosen = Floor(t / 3) % 3;
      for (let k = 0; k < 3; k++)
      {
          let y = -27 + k * 26, mood = Sin(t * .5 + k * 2.2), life = Frac(t * .03 * (1 + k * .4) + .2 + k * .27);
          let c = mood > 0 ? Mix(Neutral, Good, mood) : Mix(Neutral, Bad, -mood);
          if (k === chosen) Q(-69, y - 10, 138, 24, 5, Button1, .7 * Span(Frac(t / 3), 0, 1, .15));
          G(-58, y - 1, 9, c, .5); D(-58, y - 1, 3.8, c, 1);
          Q(-46, y - 4, 40 + 12 * k, 2.8, 1.4, Ivory, .9); Q(-46, y + 2, 66 - 9 * k, 2, 1, Gray, .55);
          Q(-46, y + 8, 106, 1.8, 0, Edge0, 1); Q(-46, y + 8, 106 * life, 1.8, 0, k === chosen ? Aqua : c, 1);
      }
  }

  function Curve(t)
  {
      let p = Min(1, Frac(t / 10) * 1.2), a = 1 - Ramp(Frac(t / 10), .94, 1);
      L(-70, 0, 70, 0, 1, Gray, .35);
      let ox = 0, oy = 0;
      for (let k = 0; k <= 70; k++)
      {
          let v = k / 70;
          if (v > p) break;
          let m = .55 * Sin(v * 7 + .6) + .28 * Sin(v * 17 + 2), x = -70 + 140 * v, y = -30 * m;
          let c = m > 0 ? Mix(Neutral, Good, m * 1.6) : Mix(Neutral, Bad, -m * 1.6);
          if (k > 0) L(ox, oy, x, y, 2, c, a);
          if (k % 9 === 5) { L(x, 40, x, 40 - 5 - 5 * N(k, 30), 2, N(k, 29) + m > .5 ? Good : Bad, .85 * a); }
          ox = x; oy = y;
      }
      G(ox, oy, 9, Ivory, .8 * a); D(ox, oy, 2.4, White, a);
  }

  function SkyLight(t, c)
  {
      let a = Span(Frac(t / 6), .1, .95, .35);
      G(0, -58, 130, c, .95 * a); G(0, -46, 80, c, .5 * a);
      Sky(26, 76, t, .9);
      Core(0, 20, 6, t, 1);
      for (let k = 0; k < 5; k++) { let at = k * 1.2566 + t * .15; Bubble(Cos(at) * 34, 20 + Sin(at) * 11, 4.5, 40 + k * 66, 0, t, 1, 0, 1); }
  }

  // ---------------------------------------------------------------- far away

  function Minds(t)
  {
      Sky(16, 80, t, .7);
      for (let m = 0; m < 3; m++)
      {
          let x = m === 0 ? -46 : m === 1 ? 6 : 50, y = (m === 1 ? 14 : -10) + 3 * Sin(t * .5 + m * 2), hue = 200 + m * 70;
          Far(x, y, m === 1 ? 7 : 5.5, hue, 1);
          for (let k = 0; k < 4 + m; k++)
          {
              let at = t * (.6 + .12 * k) + k * 1.7, r = 14 + 2.6 * k, lean = k * .9 + m, px = Cos(at) * r, py = Sin(at) * r * .4;
              D(x + px * Cos(lean) - py * Sin(lean), y + px * Sin(lean) + py * Cos(lean), 1.9, H(hue + k * 24, .45, 1), 1);
          }
      }
  }

  function Shapes(t)
  {
      // Loose, a ring, loose, a spiral, loose, two rings.
      let p = Frac(t / 18) * 3;
      let kind = Floor(p);
      let form = Span(p - kind, .15, 1, .25);
      Far(0, 0, 9, 205, 1);
      for (let k = 0; k < 9; k++)
      {
          let loose = t * (.4 + .25 * N(k, 33)) + k * 2.1, reach = 24 + 16 * N(k, 34), lean = N(k, 35) * 3;
          let ax = Cos(loose) * reach, ay = Sin(loose) * reach * .45, x0 = ax * Cos(lean) - ay * Sin(lean), y0 = ax * Sin(lean) + ay * Cos(lean);
          let at = t * .5 + (kind === 1 ? k * .62 : kind === 0 ? k * .69813 : k * 1.3963), r = kind === 0 ? 36 : kind === 1 ? 15 + k * 3 : k < 5 ? 22 : 38;
          if (kind === 2 && k >= 5) at = -t * .4 + k * 1.5708;
          let x = Mid(x0, Cos(at) * r * 1.3, form), y = Mid(y0, Sin(at) * r * .9, form);
          G(x, y, 8, H(180 + k * 14, .5, 1), .5); D(x, y, 2.7, H(180 + k * 14, .35, 1), 1);
      }
  }

  function Play(t)
  {
      // The first throw misses, the second one hits.
      let p = Frac(t / 7) * 2;
      let turn = Floor(p);
      let v = Ramp(p - turn, .1, .6), hit = turn === 1 ? Span(p - 1, .58, 1, .08) : 0;
      let wobble = hit * 4 * Sin(t * 13) * (1 - Ramp(p - 1, .6, 1));
      Far(-54, 10, 7, 205, 1); Far(52 + wobble, -8, 7 + 2 * hit, 300, 1);
      R(52, -8, 9 + 22 * Ramp(p - 1, .58, 1), 1.4, Violet, hit * (1 - Ramp(p - 1, .65, 1)));
      let x1 = turn === 0 ? 74 : 52, y1 = turn === 0 ? 36 : -8;
      Way(-54, 10, Mid(-54, x1, v), Mid(10, y1, v), 9 * v, 1.2, Aqua, .55 * (1 - Ramp(p - turn, .6, .8)));
      Mote(-54, 10, x1, y1, 9, v, 2.4, Aqua, 1);
  }

  function Duet(t)
  {
      let p = Frac(t / 9), beat = .5 - .5 * Cos(Max(0, p - .3) * 9 * 3.1416), a = Span(p, .3, .97, .05), pulse = beat * beat * a;
      for (let side = -1; side <= 1; side += 2)
      {
          G(side * 40, 0, 40, Aqua, .85 * pulse); R(side * 40, 0, 15 + 9 * pulse, 1.4, Aqua, .7 * pulse);
          Far(side * 40, 0, 7 + 1.5 * pulse, side < 0 ? 205 : 320, 1);
      }
      Way(-32, 0, 32, 0, 16, 1, H(205, .5, 1), .3 * Span(p, .02, .36, .06));
      Mote(-32, 0, 32, 0, 16, Ramp(p, .02, .3), 2.2, H(205, .5, 1), 1);
  }

  function Infinity(t)
  {
      let p = Frac(t / 10), out0 = Ramp(p, .06, .7) * (1 - Ramp(p, .9, 1)), s = Pow(.13, out0);
      for (let k = 0; k < 60; k++)
      {
          let at = k * 2.4, r = 28 * Sqrt(k + 1.5) * s * 3, x = Cos(at) * r * 1.35, y = Sin(at) * r * .8;
          if (Abs(x) < 86 && Abs(y) < 54) Far(x, y, 1.3 + 1.6 * N(k, 36) * (1 + s), 180 + 130 * N(k, 37), Ramp(out0, .1, .5));
      }
      for (let k = 0; k < 6; k++) { let at = k * 1.0472 + t * .15; Bubble(Cos(at) * 48 * s, Sin(at) * 28 * s, 8 * s, 30 + k * 55, s > .5 ? 4 : 0, t, 1, 0, 1); }
      Core(0, 0, Max(2.2, 11 * s), t, 1);
  }

  function Spiral(t)
  {
      let wave = Frac(t / 7) * 1.4, born = Frac(t / 7);
      G(0, 0, 44, Blue, .35);
      for (let arm = 0; arm < 4; arm++) for (let k = 0; k < 24; k++)
      {
          let v = (k + 1) / 24, at = arm * 1.5708 + v * 4.2 - t * .1, r = 5 + 68 * v, x = Cos(at) * r + 3 * (N(k, arm + 38) - .5), y = Sin(at) * r * .56 + 3 * (N(k, arm + 90) - .5);
          let lit = Exp(-90 * (v - wave) * (v - wave));
          G(x, y, 4 + 5 * lit, H(200 + 80 * v, .4, 1), (.35 + .6 * lit) * (1.1 - v * .5)); D(x, y, .9 + .9 * lit, Ivory, .75 + .25 * lit);
      }
      Far(0, 0, 3.4, 40, 1);
      let bx = Cos(2.4 - t * .1) * 44, by = Sin(2.4 - t * .1) * 25;
      G(bx, by, 22 * Ramp(born, 0, .3), Warm, 1 - Ramp(born, .25, .8)); D(bx, by, 2.4, White, Ramp(born, 0, .3) * (1 - Ramp(born, .8, 1)));
  }

  function Expanse(t)
  {
      let p = Frac(t / 12) * 3;
      let kind = Floor(p);
      let v = p - kind, a = Ramp(v, .05, .45) * (1 - Ramp(v, .88, 1));
      Sky(24, 84, t, .7);
      if (kind === 0)
          for (let k = 0; k < 11; k++) G((N(k, 53) - .5) * 86 + 3 * Sin(t * .3 + k), (N(k, 54) - .5) * 40, (18 + 20 * N(k, 55)) * (.4 + .6 * a), k % 2 === 0 ? H(175, .55, 1) : H(285, .5, 1), .42 * a);
      else if (kind === 1)
          for (let k = 0; k < 19; k++) { let x = (k - 9) * 7, y = 15 * Sin(k * .62 + t * .4), at = Ramp(a * 1.6 - k / 32, 0, .5); G(x, y, 7, Blue, .7 * at); D(x, y, 1.6, Ivory, at); }
      else
          for (let k = 0; k < 5; k++) { let x = -52 + k * 26 + 5 * Sin(t * .5), y = 9 * Sin(k * 1.1 + t * .4); Far(x, y, 3.6 * a, 30 + k * 20, a); D(x + 9 * Cos(t + k), y + 5 * Sin(t + k), 1.1, Ivory, .8 * a); }
      Star4(0, 0, 30 * Span(v, 0, .3, .14), White, .7 * Span(v, 0, .3, .14));
  }

  function Edge(t)
  {
      let p = Frac(t / 8), v = Ramp(p, .32, .66) * (1 - Ramp(p, .94, 1)), shift = -62 * v;
      for (let k = 0; k < 40; k++) D(Frac(N(k, 56) + shift / 200) * 200 - 100, (N(k, 57) - .5) * 88, .5 + .7 * N(k, 58), Ivory, .5);
      Core(-24 + shift, 4, 8, t, 1);
      for (let k = 0; k < 8; k++) G(94 + shift + (N(k, 53) - .5) * 34, -6 + (N(k, 54) - .5) * 30, 18, k % 2 === 0 ? H(175, .55, 1) : H(285, .5, 1), .5);
      O(-76, -44, 152, 88, 6, Edge0, .9);
      NewLight(70, -6, t * 1.4, 1 - Ramp(v, .2, .7));
      Pointer(Mid(22, -36, v), 20, 0, Span(p, .18, .8, .1));
  }

  function Sights(t)
  {
      let p = Frac(t / 12) * 3;
      let stop = Floor(p);
      let v = p - stop, move = Ramp(v, .72, 1), at = stop + move, calm = Span(v, 0, .74, .15);
      for (let k = 0; k < 40; k++) D(Frac(N(k, 56) - at / 3) * 170 - 85, (N(k, 57) - .5) * 84, .5 + .7 * N(k, 58), Ivory, .5);
      for (let s = 0; s < 4; s++)
      {
          let x = (s - at) * 130;
          if (Abs(x) > 110) continue;
          let kind = s % 3;
          if (kind === 0) for (let k = 0; k < 8; k++) G(x + (N(k, 53) - .5) * 50, -10 + (N(k, 54) - .5) * 28, 20, k % 2 === 0 ? H(175, .55, 1) : H(285, .5, 1), .45);
          else if (kind === 1) { Far(x, -10, 7, 45, 1); for (let k = 0; k < 3; k++) { let b = t * .7 + k * 2.0944; Bubble(x + Cos(b) * 26, -10 + Sin(b) * 11, 4.5, 160 + k * 60, 0, t, 1, 0, 1); } }
          else for (let k = 0; k < 44; k++) { let w = (k + 1) / 44, b = k % 2 * 3.1416 + w * 6 - t * .15; D(x + Cos(b) * 44 * w, -10 + Sin(b) * 22 * w, 1.2, H(200 + 80 * w, .3, 1), .95); }
      }
      W(stop === 0 ? X("Morgennebel", "Morning Mist") : stop === 1 ? X("Ferne Realitäten", "Distant realities") : X("Die große Spirale", "The great spiral"), 0, 33, 13, Ivory, calm);
  }

  // ---------------------------------------------------------------- what remains

  function Afterglow(t)
  {
      let come = Frac(t / 9);
      Core(0, 0, 7, t, 1);
      for (let ring = 0; ring < 3; ring++)
      {
          let w = 26 + ring * 21, h = 12 + ring * 13;
          Oval(0, 0, w, h, 0, 1, ring === 0 ? Gold : ring === 1 ? Blue : Aqua, .3);
          for (let k = 0; k < 4 + ring * 3; k++)
          {
              let at = k * 6.2832 / (4 + ring * 3) + t * (.22 - ring * .05) + ring, x = Cos(at) * w, y = Sin(at) * h;
              let last = ring === 2 && k === 0;
              let a = last ? Ramp(come, .3, .42) * (1 - Ramp(come, .95, 1)) : 1;
              if (last) { let v = Ramp(come, .05, .36); if (v < 1) { G(x * v, y * v, 9, Gold, .9); D(x * v, y * v, 2, Ivory, 1); } }
              G(x, y, 7, H(30 + 47 * k + 90 * ring, .4, 1), .6 * a); D(x, y, 1.7 + N(k, ring + 59), Ivory, a);
          }
      }
  }

  function Cradle(t)
  {
      Sky(18, 88, t, .6);
      Core(-52, -22, 5, t, .8); Oval(-52, -22, 17, 9, 0, 1, Gold, .3);
      let rock = 7 * Sin(t * .8);
      for (let k = 0; k < 24; k++)
      {
          let a0 = (20 + k * 5.83 + rock) * .01745, a1 = (25.83 + k * 5.83 + rock) * .01745;
          L(16 + Cos(a0) * 38, -12 + Sin(a0) * 34, 16 + Cos(a1) * 38, -12 + Sin(a1) * 34, 1.5, Gold, .6);
      }
      for (let k = 0; k < 5; k++)
      {
          let at = (36 + k * 27 + rock) * .01745, x = 16 + Cos(at) * 27, y = -12 + Sin(at) * 24, shine = .8 + .2 * Sin(t * 1.5 + k * 2);
          G(x, y, 12, H(35 + k * 12, .4, 1), .8 * shine); D(x, y, 3, Core1, shine);
      }
  }

  function Trail(t)
  {
      let v = Frac(t / 9), at = v * 22;
      L(-70, 26, 70, 26, 1, Gray, .5);
      for (let k = 0; k < 22; k++)
      {
          let strong = k === 14 ? 1 : .15 + .55 * N(k, 62), x = -68 + k * 6.45, near = Exp(-1.6 * (at - k - .5) * (at - k - .5));
          let c = k === 14 ? Good : Aqua;
          L(x, 26, x, 26 - 50 * strong, 2.6, Mix(c, White, .5 * near), .4 + .6 * Max(near, strong * .7));
          if (k === 14) G(x, -24, 11, Good, .7);
      }
      let px = -70 + 142 * v;
      D(px, 26, 4, White, 1); G(px, 26, 10, Aqua, .8);
  }

  /** An arc between two stars of the Afterglow. */
  function ArcBetween(t, c, bend, sameLife)
  {
      let p = Frac(t / 5), a = Span(p, 0, 1, .15);
      Stars3(t);
      if (sameLife) L(-48, 20, 48, 20, 1.2, Gray, .6);
      Way(-48, 20, 48, 20, bend, 1.4 + .8 * a, c, .4 + .55 * a);
      Mote(-48, 20, 48, 20, bend, p * 1.2, 2.3, c, 1);
      for (let side = -1; side <= 1; side += 2) { G(side * 48, 20, 14, Ivory, .6); D(side * 48, 20, 3.4, Ivory, 1); }
  }

  function Stars3(t)
  {
      for (let k = 0; k < 9; k++) D(-66 + 132 * N(k, 61), -38 + 76 * N(k, 62), .9, Ivory, .25 + .15 * Sin(t + k));
  }

  function Candle(t)
  {
      let p = Frac(t / 9), v = Ramp(p, .2, .7), child = Span(p, .68, 1, .1), flick = Sin(t * 7) * .8 + Sin(t * 11.3) * .5;
      Q(-61, 2, 13, 30, 2, Ivory, .9); L(-54.5, 2, -54.5, -4, 1.4, Gray, 1);
      G(-54.5, -11, 25, Morning, .8 + .05 * flick);
      V(-59, -9, -50, -9, -54.5 + flick * .6, -23 + flick, Morning, 1); D(-54.5, -8.5, 4.5, Morning, 1); D(-54.5, -8, 2.2, White, 1);
      // On its way the memory passes many lives.
      for (let k = 0; k < 4; k++) Bubble(-24 + k * 17, 8 - 5 * (k % 2), 5, 170 + 40 * k, 0, t, .35, 0, 1);
      Mote(-52, -14, 52, 6, 17, v, 2.5, Gold, 1);
      Bubble(54, 6, 19, 40, 3, t, 1, 0, 1);
      G(54, 6, 34, Gold, .6 * child); Symbol("melody", 54, 6, 1.15, 1.4, Gold, child, 1, .22, 3);
  }

  function Symphony(t)
  {
      for (let k = 0; k < 5; k++) L(-74, -16 + k * 8, 74, -16 + k * 8, 1, Gray, .3);
      for (let k = 0; k < 9; k++)
      {
          let v = Frac(t / 12 + k / 9), x = 74 - 148 * v, y = 16 - 4 * Floor(9 * N(k, 65)), a = Sin(v * 3.1416), now = Exp(-.012 * x * x);
          let c = H(30 + 40 * k, .4, 1);
          G(x, y, 8 + 12 * now, c, (.3 + .7 * now) * a);
          D(x, y, 3.6, Mix(c, White, .4 * now), a); L(x + 3, y, x + 3, y - 17, 1.4, Mix(c, White, .4 * now), a);
          R(x, y, 4 + 16 * Frac(-x / 40 + 10), 1, c, now * .4 * a);
      }
      for (let k = 0; k < 6; k++) D(-15 + k * 6, 38, k === 5 ? 1.4 + .5 * Sin(t * 2) : 1.7, k === 5 ? Gray : Gold, .9);
  }

  function Gift(t)
  {
      let p = Frac(t / 9 + .1), a = Span(p, .12, .94, .1);
      G(0, 46, 90, Morning, .45 * a); Sun(0, 46, 17, t, Morning, .9 * a);
      Q(-52, -40, 104, 66, 8, Panel0, .96 * a); O(-52, -40, 104, 66, 8, Edge0, a);
      R(-31, -9, 14, 1, Edge0, a); Symbol("home", -31, -9, 1.05, 1.2, Paper, a, Ramp(p, .25, .55), 0, 0);
      for (let k = 0; k < 5; k++) Q(-9, -29 + k * 10, (k === 4 ? 30 : 46 + 8 * N(k, 66)) * Ramp(p, .22 + k * .07, .32 + k * .07), 2.6, 1.3, k === 0 ? Gold : Ivory, .85 * a);
  }

  function Book(t)
  {
      let p = Frac(t / 11), all = 1 - Ramp(p, .94, 1);
      Sky(22, 92, t, .5);
      for (let k = 0; k < 7; k++)
      {
          let x = -56 + k * 18.5, y = 22 * Sin(k * 1.9 + .5), born = .05 + k * .105, a = Ramp(p, born, born + .06) * all, flash = Span(p, born, born + .14, .05);
          if (k > 0)
          {
              let join = Ramp(p, born + .02, born + .1), x0 = x - 18.5, y0 = 22 * Sin((k - 1) * 1.9 + .5);
              L(x0, y0, Mid(x0, x, join), Mid(y0, y, join), 1, Blue, .55 * join * all);
          }
          G(x, y, 9 + 10 * flash, Gold, .8 * a); D(x, y, 2.3, Ivory, a); Star4(x, y, 15 * flash, Gold, .9 * flash);
      }
  }

  function Gallery(t)
  {
      let p = Frac(t / 14) * 4;
      let now = Floor(p);
      for (let k = 0; k < 4; k++)
      {
          let x = -57 + k * 38, there = now > k ? 1 : now === k ? Ramp(p - now, 0, .75) : 0, a = 1 - Ramp(p, 3.88, 4);
          Q(x - 16, -20, 32, 40, 3, Panel0, .9); O(x - 16, -20, 32, 40, 3, k === now ? Aqua : Edge0, .9);
          Symbol("boat", x, 0, 1.45, 1.2, Paper, a, there * (k === 0 ? .75 : 1), k === 0 ? .75 : k === 1 ? .36 : k === 2 ? .14 : 0, 9 + k * 5);
      }
      W(X("mit jedem Leben sicherer", "surer with every life"), 0, 34, 13, Gray, .9);
  }

  function Wishes(t)
  {
      let p = Frac(t / 10), v = Ramp(p, .16, .46), true0 = Span(p, .66, 1, .1);
      Core(26, 2, 12, t, 1);
      let x = Mid(-50, 26, v), y = Mid(4, -30, v), s = 1.15 - .3 * v;
      G(0, -58, 120, Gold, .7 * true0);
      R(-50, 4, 19, 1.2, Aqua, .5 * (1 - v)); D(x, y, 17 * s, Panel0, .55); R(x, y, 17 * s, 1.2, Mix(Aqua, Good, true0), 1 - Ramp(p, .95, 1));
      Symbol("wave", x, y, 1.15 * s, 1.5, Mix(Aqua, Good, true0), 1 - Ramp(p, .95, 1), 1, 0, 0);
      for (let k = 0; k < 8; k++) { let at = k * .7854 + .2, r = 18 + 16 * Ramp(p, .66, .95); D(x + Cos(at) * r, y + Sin(at) * r, 1.5, Good, true0); }
  }

  function Memories(t)
  {
      let p = Frac(t / 11 + .12), named = Ramp(p, .58, .7), all = 1 - Ramp(p, .94, 1);
      for (let k = 0; k < 3; k++)
      {
          // Three memories come from three lives and find their place.
          let x = k === 0 ? -34 : k === 1 ? 4 : 38, y = k === 0 ? 6 : k === 1 ? -26 : 0, come = Ramp(p, .05 + k * .14, .2 + k * .14), x0 = x + 30 * (k - 1), y0 = 60;
          let x1 = k === 0 ? 4 : k === 1 ? 38 : -34, y1 = k === 0 ? -26 : k === 1 ? 0 : 6;
          if (k < 2) L(x, y, Mid(x, x1, named), Mid(y, y1, named), 1.2, Dreamy, .8 * all * named);
          if (come < 1 && come > 0) Mote(x0, y0, x, y, 0, come, 2.2, H(30 + 100 * k, .4, 1), 1);
          let a = Ramp(come, .9, 1) * all;
          G(x, y, 13, H(30 + 100 * k, .4, 1), .8 * a); D(x, y, 3, Ivory, a);
      }
      W(X("Heimkehr", "Homecoming"), 2, 32, 15, Dreamy, named * all);
  }

  function Universe(t)
  {
      let grown = .5 - .5 * Cos(t * .5);
      for (let k = 0; k < 12; k++)
      {
          let x = (N(k, 67) - .5) * 140 + 4 * Sin(t * .2 + k), y = (N(k, 68) - .5) * 56 + x * .16;
          G(x, y, 28 + 20 * N(k, 69), Mix(Slate, H(k % 3 === 0 ? 320 : k % 3 === 1 ? 185 : 35, .6, 1), grown), .16 + .3 * grown);
      }
      Sky(44, 96, t, 1.2);
      for (let k = 0; k < 4; k++) { let x = -34 + k * 20, y = -18 + 9 * Sin(k * 2.3); if (k > 0) L(x - 20, -18 + 9 * Sin((k - 1) * 2.3), x, y, .9, Ivory, .5 * grown); D(x, y, 1.8, White, .3 + .7 * grown); }
  }

  // ---------------------------------------------------------------- the local AI

  function AiSign0(state, x, y, s, t, a)
  {
      if (state === 0) R(x, y, 5 * s, 1.5 * s, Gray, a);
      else if (state === 1)
      {
          let fall = Frac(t * .7) * 2 * s;
          L(x, y - 6 * s + fall, x, y + 1 * s + fall, 1.4 * s, Aqua, a); L(x - 3 * s, y - 2 * s + fall, x, y + 1 * s + fall, 1.4 * s, Aqua, a); L(x + 3 * s, y - 2 * s + fall, x, y + 1 * s + fall, 1.4 * s, Aqua, a);
          L(x - 6 * s, y + 6 * s, x + 6 * s, y + 6 * s, 1.4 * s, Aqua, a);
      }
      else if (state === 2) A(x, y, 5 * s, 1.5 * s, Frac(t * .28) * 360, Frac(t * .28) * 360 + 250, Aqua, a);
      else if (state === 3)
      {
          L(x - 5 * s, y + 4 * s, x + 3 * s, y - 5 * s, 3 * s, Gold, a); V(x - 7.4 * s, y + 6.6 * s, x - 6.2 * s, y + 3 * s, x - 3.8 * s, y + 5 * s, Gold, a);
          L(x, y + 6.4 * s, x + 7 * s * Min(1, Frac(t * .45) * 1.4), y + 6.4 * s, 1.3 * s, Gold, a);
      }
      else if (state === 6) D(x, y, 5 * s, Aqua, a);
      else if (state === 4) { Q(x - 3.8 * s, y - 4.6 * s, 2.5 * s, 9.2 * s, .5 * s, Aqua, a); Q(x + 1.3 * s, y - 4.6 * s, 2.5 * s, 9.2 * s, .5 * s, Aqua, a); }
      else if (state === 5) Moon(x, y, 5.6 * s, NightBlue, a);
      else { L(x, y - 6 * s, x + 7 * s, y + 6 * s, 1.4 * s, Bad, a); L(x + 7 * s, y + 6 * s, x - 7 * s, y + 6 * s, 1.4 * s, Bad, a); L(x - 7 * s, y + 6 * s, x, y - 6 * s, 1.4 * s, Bad, a); L(x, y - 1.6 * s, x, y + 2 * s, 1.4 * s, Bad, a); D(x, y + 4 * s, .8 * s, Bad, a); }
  }

  function AiState(t)
  {
      let now = Floor(t / 1.8) % 8;
      for (let k = 0; k < 8; k++)
      {
          let x = -57 + (k % 4) * 38, y = k < 4 ? -20 : 20, lit = k === now ? Span(Frac(t / 1.8), 0, 1, .2) : 0;
          Q(x - 16, y - 14, 32, 28, 10, Mix(Button0, Button1, lit), 1); O(x - 16, y - 14, 32, 28, 10, Mix(Edge0, Aqua, lit), 1);
          AiSign0(k, x, y, 1.2 + .2 * lit, t, 1);
      }
  }

  function AiLine(t)
  {
      // The foot of the button bar, with its words changing.
      let p = Frac(t / 12) * 3;
      let now = Floor(p);
      let a = Span(p - now, 0, 1, .12);
      let c = now === 0 ? Gold : now === 1 ? NightBlue : Aqua;
      Q(-73, -36, 146, 72, 7, Panel0, .9); O(-73, -36, 146, 72, 7, Edge0, 1);
      for (let k = 0; k < 6; k++) Q(-66 + (k % 3) * 45, -29 + (k < 3 ? 0 : 19), 42, 15, 7, Button0, 1);
      Q(-66, 11, 132, 19, 9, c, (.13 + .05 * Sin(t * 2.2)) * a);
      AiSign0(now === 0 ? 3 : now === 1 ? 5 : 6, -55, 20.5, .8, t, a);
      W(now === 0 ? X("schreibt", "writing") : now === 1 ? X("ruht", "resting") : X("bereit", "ready"), 6, 20.5, 13, Mix(c, White, .25), a);
  }

  function AiMark(t)
  {
      let p = Frac(t / 6), pulse = .5 + .5 * Sin(t * 2);
      Q(-73, -40, 146, 80, 7, Panel0, .8); O(-73, -40, 146, 80, 7, Edge0, .9);
      G(-58, -4, 14 + 4 * pulse, Good, .5); LogLine(-4, "star", t, 1);
      LogLine(-27, "good", t, .5); Q(-44, -28.4, 90, 2.8, 1.4, Gray, .4); LogLine(19, "bad", t, .5); Q(-44, 17.6, 72, 2.8, 1.4, Gray, .4);
      // The line is being written.
      let w = 104 * Ramp(p, .05, .6);
      Q(-44, -5.5, w, 3.2, 1.6, Ivory, .95 * (1 - Ramp(p, .94, 1))); L(-42 + w, -10, -42 + w, 2, 1.3, Gold, .5 + .5 * Sin(t * 7));
  }

  function AiSpeech(t)
  {
      let p = Frac(t / 14) * 4;
      let stage = Floor(p);
      let a = Span(p - stage, 0, 1, .15);
      W(stage === 0 ? "xk rn otfa" : stage === 1 ? "bababa luu" : stage === 2 ? X("Haus … Regen da", "house … rain there") : X("Es regnet auf das Haus.", "It rains on the house."), 0, -8, 15, Mix(Gray, Ivory, stage / 3), a);
      for (let k = 0; k < 4; k++) { Q(-46 + k * 24, 20, 20, 4, 2, Edge0, 1); Q(-46 + k * 24, 20, 20 * (k < stage ? 1 : k === stage ? p - stage : 0), 4, 2, Gold, .95); }
  }

  function AiSketch(t)
  {
      let p = Frac(t / 12) * 3;
      let now = Floor(p);
      let v = p - now, a = 1 - Ramp(v, .9, 1);
      Q(-60, -36, 72, 72, 4, Panel0, .95); O(-60, -36, 72, 72, 4, Edge0, 1);
      Symbol("tree", -24, 0, 3.2, 1.7, Paper, a, Ramp(v, .03, .55), now === 0 ? .95 : now === 1 ? .4 : .04, 13);
      let seen = Ramp(v, .55, .66) * a;
      W(now === 0 ? "2" : now === 1 ? "6" : "9", 44, -7, 26, now === 2 ? Good : Ivory, seen);
      for (let k = 0; k < 10; k++) D(26 + k * 4, 16, 1.4, k < (now === 0 ? 2 : now === 1 ? 6 : 9) ? Good : Edge0, Max(.4, seen));
      if (now === 2) Star4(44, -28, 7 * seen, Good, seen);
  }

  function AiHand(t)
  {
      // The same house in four hands.
      for (let k = 0; k < 4; k++)
      {
          let x = -57 + k * 38, lit = .55 + .45 * Sin(t * .9 - k * 1.2), shown = Ramp(Frac(t / 10), .02 + k * .08, .3 + k * .08), a = lit * (1 - Ramp(Frac(t / 10), .94, 1));
          let c = H(40 + k * 70, .35, 1);
          let lean = k === 2 ? 7 : 0;
          let w = shown * 5;
          if (k === 0) { L(x - 11, 14, x - 11, 0, 2, c, a * Min(1, w)); A(x, 0, 11, 2, 180, 180 + 180 * Min(1, Max(0, w - 1)), c, a); L(x + 11, 0, x + 11, 14, 2, c, a * Min(1, Max(0, w - 2))); A(x, 12, 11, 2, 10, 170, c, a * Min(1, Max(0, w - 3))); }
          else if (k === 3) { D(x - 11, 14, 2, c, a * Min(1, w)); D(x - 11, -2, 2, c, a * Min(1, Max(0, w - 1))); D(x, -15, 2, c, a * Min(1, Max(0, w - 2))); D(x + 11, -2, 2, c, a * Min(1, Max(0, w - 3))); D(x + 11, 14, 2, c, a * Min(1, Max(0, w - 4))); }
          else
          {
              L(x - 11, 14, x - 11 + lean, -2, 1.6, c, a * Min(1, w)); L(x - 11 + lean, -2, x + lean * 1.8, -15, 1.6, c, a * Min(1, Max(0, w - 1))); L(x + lean * 1.8, -15, x + 11 + lean, -2, 1.6, c, a * Min(1, Max(0, w - 2)));
              L(x + 11 + lean, -2, x + 11, 14, 1.6, c, a * Min(1, Max(0, w - 3))); L(x + 11, 14, x - 11, 14, 1.6, c, a * Min(1, Max(0, w - 4)));
          }
      }
  }

  function AiWait(t)
  {
      let p = Frac(t / 8), waits = 1 - Ramp(p, .7, .74), move = p < .7 ? 0 : (p - .7) * 8;
      let go = Ramp(p, .72, .98);
      Bubble(-40, 0, 23, 180, 8, Floor(t / 8) * 2.4 + move, 1, 0, 1 - .3 * waits);
      G(-40, 0, 46, Good, .6 * go * (1 - Ramp(p, .9, 1)));
      for (let k = 0; k < 3; k++) D(-47 + k * 7, -33, 1.9, Gold, waits * (.35 + .65 * Max(0, Sin(t * 3 - k * .8))));
      Q(0, -25, 72, 50, 5, Panel0, .95); O(0, -25, 72, 50, 5, Edge0, 1);
      for (let k = 0; k < 3; k++) Q(8, -14 + k * 12, (k === 2 ? 34 : 54) * Ramp(p, .04 + k * .21, .24 + k * .21), 2.8, 1.4, Ivory, .9);
      let row = p < .24 ? 0 : p < .45 ? 1 : 2;
      let px = 8 + (row === 2 ? 34 : 54) * Ramp(p, .04 + row * .21, .24 + row * .21), py = -14 + row * 12;
      L(px + 1, py, px + 8, py - 10, 2.4, Gold, waits);
  }

  return Picture;
}
