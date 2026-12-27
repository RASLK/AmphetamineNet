#pragma once
#import <AppKit/AppKit.h>
#import <QuartzCore/QuartzCore.h>

typedef NS_ENUM(NSInteger, State) { Endless, Timed, Process, Pause, Idle, Waiting, Fail, Restore };
typedef NS_ENUM(NSInteger, Theme) {
    Winter,
    Night,
    Dawn,
    Sunset,
    Forest,
    Glass,
    Aurora,
    Ocean,
    Sakura,
    Dunes,
    Cosmos,
    City,
    Rain,
    Koi,
    Vinyl,
    Rail,
    Balloon,
    Ink,
    ThemeCount
};
enum { CompactArtWidth = 30, WideArtWidth = 72 };
typedef struct {
    State state;
    Theme theme;
    BOOL dark, warning, opaqueGlass, wide;
    double display, lid, phase, hover, fraction, mains;
    State fromState;
    double outgoing;
} Look;

static NSSize FoldSize(Look s)
{
    return NSMakeSize(s.wide ? WideArtWidth : CompactArtWidth, 20);
}

static inline double ease(double a)
{
    a = fmin(1, fmax(0, a));
    return a * a * (3 - 2 * a);
}
static inline double lerp(double a, double b, double t)
{
    return a + (b - a) * t;
}
static inline unsigned mix(unsigned a, unsigned b, double t)
{
    unsigned out = 0;
    for (int s = 0; s < 24; s += 8) {
        out |= (unsigned)lround(lerp((a >> s) & 255, (b >> s) & 255, t)) << s;
    }
    return out;
}
static NSColor *color(unsigned rgb)
{
    return [NSColor colorWithSRGBRed:((rgb >> 16) & 255) / 255.
                               green:((rgb >> 8) & 255) / 255.
                                blue:(rgb & 255) / 255.
                               alpha:1];
}
static NSBezierPath *path(void)
{
    NSBezierPath *p = NSBezierPath.bezierPath;
    p.lineCapStyle = NSLineCapStyleRound;
    p.lineJoinStyle = NSLineJoinStyleRound;
    return p;
}
#define PT(x, y) NSMakePoint(x, y)
static NSBezierPath *box(double x, double y, double w, double h, double r)
{
    return [NSBezierPath bezierPathWithRoundedRect:NSMakeRect(x, y, w, h) xRadius:r yRadius:r];
}
static void fill(NSBezierPath *p, unsigned rgb)
{
    [color(rgb) setFill];
    [p fill];
}
static void stroke(NSBezierPath *p, double w, unsigned rgb)
{
    [color(rgb) setStroke];
    p.lineWidth = w;
    [p stroke];
}
static void line(double x, double y, double xx, double yy, double w, unsigned rgb)
{
    NSBezierPath *p = path();
    [p moveToPoint:PT(x, y)];
    [p lineToPoint:PT(xx, yy)];
    stroke(p, w, rgb);
}
static void dot(double x, double y, double r, unsigned rgb)
{
    fill([NSBezierPath bezierPathWithOvalInRect:NSMakeRect(x - r, y - r, 2 * r, 2 * r)], rgb);
}
static unsigned tint(Theme t, BOOL dark)
{
    const unsigned lightBar[ThemeCount] = {0x304d9d, 0x5c42ae, 0x095fa2, 0xa13430, 0x086946, 0x354e74,
                                           0x156c73, 0x016882, 0xa22760, 0x9e4820, 0x6a319d, 0x284778,
                                           0x354a6b, 0x247a68, 0x73304f, 0x20515a, 0x2785aa, 0x5b4b42};
    const unsigned darkBar[ThemeCount] = {0xaccfff, 0xbba4ff, 0x87ceff, 0xff977e, 0x7adfa4, 0xc5ddff,
                                          0x7dffdb, 0x78edff, 0xffafd2, 0xffcd88, 0xe0b4ff, 0xffd69a,
                                          0x9cbde0, 0x91ead2, 0xffa6bd, 0x8ed0d1, 0x97e2fa, 0xe4cbb0};
    return dark ? darkBar[t] : lightBar[t];
}
static BOOL active(State s)
{
    return s == Timed || s == Endless || s == Process;
}

// Waiting may describe a slow release of a lit, closed cover or a start
// with no confirmed request. Keep the existing surface in the former case.
static double surfaceStrength(Look s)
{
    double target = active(s.state) || (s.state == Waiting && (s.lid > 0 || s.display > 0));
    if (s.outgoing <= 0) {
        return target;
    }
    double source = s.fromState == Waiting ? fmax(s.lid, s.display) : active(s.fromState);
    return lerp(target, source, s.outgoing);
}

static BOOL hasSurface(Look s)
{
    return surfaceStrength(s) > 0;
}

// The camera rises as the screen turns towards the keyboard. In projection
// the far edge crosses the hinge: first we see the display, then its back.
// Evaluate from the absolute pose so a reversal retraces the same path.
typedef struct {
    NSRect plane;
    double hinge, front;
    BOOL cover;
} FoldProjection;

static FoldProjection projectFold(Look s)
{
    const double height = 17.1, depth = 7.6;
    double angle = (M_PI_2 + asin(depth / height)) * s.lid + .2 * sin(M_PI * s.lid);
    double elevation = .5 - .5 * cos(M_PI * s.lid);
    // Let the hinge rise late in the turn so the keyboard is visible before
    // the cover settles against the base.
    double hinge = lerp(17.5, 8.9, elevation * elevation);
    double extent = height * cos(angle);
    // Keep the metal edge visible at the point where the glass is edge-on.
    double thickness = 1.58 * sin(M_PI * s.lid);
    double projected = hypot(extent, thickness);
    double width = lerp(s.wide ? 34 : 26.5, s.wide ? 37 : 28, sin(M_PI_2 * s.lid));
    NSRect plane =
        NSMakeRect((FoldSize(s).width - width) * .5, hinge - .5 * (extent + projected), width, projected);
    double front = 17.5 - ease((s.lid - .76) / .24);
    return (FoldProjection){plane, hinge, front, extent < 0};
}

static double foldSymbolHeight(double lid)
{
    return lerp(14.08, 7.6, ease((lid - .4) / .55));
}

static NSRect glassFrame(Look s)
{
    NSRect plane = projectFold(s).plane;
    return NSHeight(plane) > 3 ? NSInsetRect(plane, 1.7, 1.45) : NSZeroRect;
}

static NSColor *alphaColor(unsigned rgb, double a)
{
    return [color(rgb) colorWithAlphaComponent:MIN(1, MAX(0, a))];
}
static void shade(NSBezierPath *path, double angle, NSColor *a, NSColor *b, NSColor *c)
{
    NSGradient *g = [[NSGradient alloc] initWithColors:@[ a, b, c ]];
    [g drawInBezierPath:path angle:angle];
}
static void radiance(double x, double y, double radius, unsigned rgb, double alpha)
{
    NSGradient *g = [[NSGradient alloc] initWithStartingColor:alphaColor(rgb, alpha)
                                                  endingColor:alphaColor(rgb, 0)];
    [g drawFromCenter:PT(x, y) radius:0 toCenter:PT(x, y) radius:radius options:0];
}
static void glint(double x, double y, double size, unsigned ink, double alpha)
{
    NSBezierPath *star = path();
    [star moveToPoint:PT(x, y - size)];
    [star curveToPoint:PT(x + size * .82, y)
         controlPoint1:PT(x + .12 * size, y - .18 * size)
         controlPoint2:PT(x + .19 * size, y - .14 * size)];
    [star curveToPoint:PT(x, y + size)
         controlPoint1:PT(x + .19 * size, y + .14 * size)
         controlPoint2:PT(x + .12 * size, y + .18 * size)];
    [star curveToPoint:PT(x - size * .82, y)
         controlPoint1:PT(x - .12 * size, y + .18 * size)
         controlPoint2:PT(x - .19 * size, y + .14 * size)];
    [star curveToPoint:PT(x, y - size)
         controlPoint1:PT(x - .19 * size, y - .14 * size)
         controlPoint2:PT(x - .12 * size, y - .18 * size)];
    [alphaColor(ink, alpha) setFill];
    [star fill];
}
static void lens(Look s, double w, double h, unsigned glass, unsigned ink, double light)
{
    double a = 2 * M_PI * s.phase;
    double bias = .5 - .5 * cos(a - .32);
    double shift = w * (.12 + .65 * bias + .14 * s.hover);
    NSBezierPath *field = box(0, 0, w, h, 0);
    unsigned cool = mix(0x295a91, 0x92d4ff, light);
    unsigned opal = mix(0x71579f, 0xbaa4ff, light);
    double alpha = .61 + .27 * s.display;
    shade(field, 110, alphaColor(mix(glass, cool, .19), alpha), alphaColor(glass, alpha + .06),
          alphaColor(mix(glass, opal, .24), alpha));
    // Two wide caustics bend in opposite directions, leaving the central glyph clear.
    radiance(w * .86 - .23 * shift, h * .97, w * .42, 0x68ceff, .33 + .17 * s.hover);
    radiance(.16 * shift, 0, w * .38, 0xc3acff, .16 + .15 * bias);
    NSBezierPath *reflection = path();
    [reflection moveToPoint:PT(-1, h * .68)];
    [reflection curveToPoint:PT(w + 1, h * .21)
               controlPoint1:PT(shift * .65, h * (.18 + .28 * bias))
               controlPoint2:PT(shift, h * (.99 - .14 * bias))];
    [reflection lineToPoint:PT(w + 1, -1)];
    [reflection lineToPoint:PT(-1, -1)];
    [reflection closePath];
    shade(reflection, 76, alphaColor(0xffffff, .26), alphaColor(0xffffff, .046), alphaColor(0xffffff, .13));
    NSBezierPath *arc = path();
    [arc moveToPoint:PT(w * .36, h + 1)];
    [arc curveToPoint:PT(w + 1, -1)
        controlPoint1:PT(w * .72, h * .76)
        controlPoint2:PT(w * .71 + .11 * shift, h * (.73 - .30 * bias))];
    [arc lineToPoint:PT(w + 1, h + 1)];
    [arc closePath];
    shade(arc, -22, alphaColor(0xba9dff, .13), alphaColor(0x86cfff, .34), alphaColor(0xffffff, .03));
    // Short, curved reflections sit just inside the glass.
    radiance(shift, h * .035, 5.1 + 1.6 * s.hover, 0xffffff, .26 + .21 * s.hover);
    NSBezierPath *shine = path();
    double highlight = h * (.26 + .2 * bias);
    [shine moveToPoint:PT(.53, highlight)];
    [shine curveToPoint:PT(4.7 + .3 * shift, .49) controlPoint1:PT(.83, .64) controlPoint2:PT(.93, .04)];
    [alphaColor(0xffffff, .6 + .35 * s.hover) setStroke];
    shine.lineWidth = .49;
    [shine stroke];
    radiance(w - shift, h * 1.03, 4.7, 0xb1f4ff, .24 + .11 * s.hover);
    NSBezierPath *rim = box(.23, .18, w - .46, h - .36, 2.1);
    stroke(rim, .46, mix(glass, ink, .23));
}
static void bezel(Look s, NSBezierPath *outside, NSBezierPath *inside, unsigned border)
{
    NSBezierPath *band = [outside copy];
    [band appendBezierPath:inside];
    band.windingRule = NSWindingRuleEvenOdd;
    double strength = surfaceStrength(s);
    if (s.theme == Glass && !s.opaqueGlass && strength > 0) {
        if (strength < 1) {
            fill(band, border);
            [NSGraphicsContext saveGraphicsState];
            CGContextRef ctx = NSGraphicsContext.currentContext.CGContext;
            CGContextSetAlpha(ctx, strength);
            CGContextBeginTransparencyLayer(ctx, NULL);
        }
        double metal = .65 * s.lid;
        unsigned a = mix(s.dark ? 0xffffff : 0x0d1526, border, metal);
        unsigned b = mix(s.dark ? 0x8eabc9 : 0x637b99, border, metal);
        unsigned c = mix(s.dark ? 0xf9fcff : 0x20324b, border, metal);
        double phase = sin(s.phase * M_PI * 2.);
        shade(band, 29 + 21 * phase, color(a), color(b), color(c));
        [NSGraphicsContext saveGraphicsState];
        [band addClip];
        NSRect bounds = outside.bounds;
        // Limit the white reflection where it can wash out the dark rim.
        double reflection = s.dark ? 1 : .52 + .48 * s.display;
        radiance(NSMidX(bounds) + .36 * phase * NSWidth(bounds), NSMinY(bounds), 7, 0xffffff, .9 * reflection);
        radiance(NSMidX(bounds) - .38 * phase * NSWidth(bounds), NSMaxY(bounds) - 1, 6, 0xc0f4ff, .73 * reflection);
        [NSGraphicsContext restoreGraphicsState];
        if (strength < 1) {
            CGContextEndTransparencyLayer(NSGraphicsContext.currentContext.CGContext);
            [NSGraphicsContext restoreGraphicsState];
        }
    } else if (strength == 0 || s.opaqueGlass) {
        fill(band, border);
    } else {
        unsigned edge = tint(s.theme, s.dark);
        shade(band, 24, color(border), color(mix(border, edge, strength * (.55 - .4 * s.display))), color(border));
    }
}

static double stateWeight(Look s, State state)
{
    return lerp(s.state == state, s.fromState == state, s.outgoing);
}

// Leave quiet space behind the mark, especially in the compact view.
static double spaceForDetail(double x, double w, Look s)
{
    double margin = lerp(4.25, s.wide ? 7.1 : 5.45, stateWeight(s, Endless));
    return ease((fabs(x - w * .5) - margin) / 1.55);
}
static NSBezierPath *dune(double w, double h, double y, double lift, double drift)
{
    NSBezierPath *p = path();
    [p moveToPoint:PT(0, y)];
    [p curveToPoint:PT(w, y - .63 * lift)
        controlPoint1:PT(w * (.48 + drift), y - 2.15 * lift)
        controlPoint2:PT(w * (.59 + drift), y + 1.93 * lift)];
    [p lineToPoint:PT(w, h)];
    [p lineToPoint:PT(0, h)];
    [p closePath];
    return p;
}
static void winterSky(Look s, double w, double h, double elapsed, double light, unsigned ink)
{
    double a = M_PI * 2 * s.phase, breeze = sin(a);
    double level = h * (.875 - .22 * elapsed);
    NSBezierPath *hill = dune(w, h, level, 1.56 - .7 * s.lid, .052 * breeze);
    unsigned ice = mix(0xe4f4ff, 0x527aba, light);
    unsigned frost = mix(0x86baff, 0x7197dc, light);
    double frostOpacity = 1 - .6 * s.lid;
    shade(hill, 74, alphaColor(ice, .82 * frostOpacity), alphaColor(frost, .53 * frostOpacity),
          alphaColor(ice, .57 * frostOpacity));
    radiance(w * .09, h * .74, 5.3, 0x85bcff, .32);
    int flakes = s.wide ? 9 : 8;
    for (int i = 0; i < flakes; i++) {
        double t = fmod((i * 7 % flakes) / (double)flakes + s.phase * (i % 2 + 1), 1.);
        double px = ((i * 5 % flakes) + .5) * w / flakes + .85 * sin(a + i * .97);
        double fade = spaceForDetail(px, w, s) * sin(M_PI * t);
        if (fade < .035) {
            continue;
        }
        [alphaColor(ink, fade * (.81 + .19 * elapsed)) setFill];
        double r = .46 + (i % 3) * .144 + .13 * s.hover;
        [[NSBezierPath bezierPathWithOvalInRect:NSMakeRect(px - r, h * t - r, 2 * r, 2 * r)] fill];
    }
    NSBezierPath *wire = path();
    double sag = 1.89 + .17 * breeze - 1.33 * s.lid;
    [wire moveToPoint:PT(-.12, -.16)];
    [wire curveToPoint:PT(w + .12, -.16)
         controlPoint1:PT(w / 3., 1.333 * sag)
         controlPoint2:PT(2 * w / 3., 1.333 * sag)];
    [alphaColor(ink, .52) setStroke];
    wire.lineWidth = .47;
    [wire stroke];
    const unsigned darkBulbs[] = {0xa8caff, 0xff6a86, 0xff6a86, 0xa8caff};
    const unsigned lightBulbs[] = {0x386ead, 0xc81c47, 0xc81c47, 0x386ead};
    const double outside[] = {.08, .184, .816, .92};
    const double inside[] = {.09, .295, .705, .91};
    for (int i = 0; i < 4; i++) {
        double t = lerp(inside[i], outside[i], s.lid);
        double pulse = .5 + .5 * cos(a * 2 - i * 1.52);
        double x = w * t, y = sag * 4 * t * (1 - t) + .37;
        unsigned hue = mix(darkBulbs[i], lightBulbs[i], light);
        double r = .68 + .52 * pulse - .18 * s.lid;
        radiance(x, y, r * 2.6, hue, .23 + .46 * pulse);
        dot(x, y, r, hue);
        dot(x - .22 * r, y - .32 * r, .34 * r, mix(hue, 0xffffff, .49 + .36 * pulse));
    }
}
static void pine(double x, double y, double w, double h, double lean, unsigned rgb, double op)
{
    NSBezierPath *p = path();
    [p moveToPoint:PT(x + lean, y - h)];
    for (int k = 0; k < 3; k++) {
        double r = w * (.28 + .095 * k);
        [p lineToPoint:PT(x + r, y - h * (.48 - .24 * k))];
        if (k < 2) {
            [p lineToPoint:PT(x + r * .51, y - h * (.49 - .24 * k))];
        }
    }
    for (int k = 2; k >= 0; k--) {
        double r = w * (.28 + .095 * k);
        [p lineToPoint:PT(x - r, y - h * (.48 - .24 * k))];
        if (k > 0) {
            [p lineToPoint:PT(x - (r - .095 * w) * .51, y - h * (.73 - .24 * k))];
        }
    }
    [p closePath];
    [alphaColor(rgb, op) setFill];
    [p fill];
}
static void forestSky(Look s, double w, double h, double elapsed, double light)
{
    double angle = s.phase * 2 * M_PI;
    unsigned haze = mix(0x4aa48c, 0x2f9573, light), green = mix(0x8ddda5, 0x087d5d, light);
    unsigned lit = mix(0xebffb8, 0x00634b, light);
    fill(dune(w, h, h * .64, h * .13, .09 * sin(angle)), mix(haze, mix(0x001d1a, 0xc1f7de, light), .68));
    for (int i = 0; i < 7; i++) {
        double px = (i + .52) * w / 7;
        double height = h * (.28 + (i * 7 % 5) * .11 + .045 * cos(angle + i));
        pine(px, h + .3, 5.6, height, .26 * sin(angle + i * .7), green, .3);
    }
    if (!s.wide) {
        pine(w * .115, h + .35, 6.6, h * .79, .28 * sin(angle), green, .81);
        pine(w * .915, h + .25, 6.8, h * .62, .31 * cos(angle), green, .75);
    }
    for (int i = 0; i < 5; i++) {
        double x = (.12 + i * .194) * w + 1.7 * sin(angle + i * 1.78), y = h * (.42 + .24 * sin(angle + i * 3.82));
        double t = spaceForDetail(x, w, s) * (.5 + .5 * sin(angle + i * 2.66));
        if (t < .04) {
            continue;
        }
        radiance(x, y, 3.7, lit, .48 * t);
        dot(x, y, (.25 + .92 * t) * (.81 + .33 * elapsed), lit);
    }
}

static NSBezierPath *ridge(double w, double h, double y, double peak, double hip)
{
    NSBezierPath *hill = path();
    [hill moveToPoint:PT(0, h * y)];
    [hill lineToPoint:PT(w * .27, h * peak)];
    [hill lineToPoint:PT(w * .39, h * (peak + .14))];
    [hill lineToPoint:PT(w * .47, h * (peak + .11))];
    [hill lineToPoint:PT(w * .72, h * hip)];
    [hill lineToPoint:PT(w, h * (hip - .14))];
    [hill lineToPoint:PT(w, h)];
    [hill lineToPoint:PT(0, h)];
    [hill closePath];
    return hill;
}
static void crescent(double x, double y, double r, unsigned hue)
{
    NSBezierPath *arc = path();
    [arc moveToPoint:PT(x + r * .16, y - r)];
    [arc curveToPoint:PT(x + r, y + r * .24)
        controlPoint1:PT(x - .36 * r, y - r * .24)
        controlPoint2:PT(x + .19 * r, y + r * .51)];
    [arc curveToPoint:PT(x - r * .87, y + r * .52)
        controlPoint1:PT(x + r * .75, y + 1.23 * r)
        controlPoint2:PT(x - .48 * r, y + 1.21 * r)];
    [arc curveToPoint:PT(x + r * .16, y - r)
        controlPoint1:PT(x - 1.42 * r, y - .25 * r)
        controlPoint2:PT(x - .66 * r, y - r * 1.12)];
    [arc closePath];

    fill(arc, hue);
}
static void orbitSky(Look s, double w, double h, double elapsed, double light)
{
    double angle = s.phase * 2 * M_PI, drift = sin(angle);
    BOOL night = s.theme == Night, evening = s.theme == Sunset;
    double r = s.wide ? 1.89 : 1.49;
    double x = w - r - ((s.wide ? 1.84 + .57 * drift : .75) + 1.55 * s.lid);
    double y = h * (evening ? .27 + .44 * elapsed : .68 - .42 * elapsed) - (1.54 - .92 * s.lid);
    y = fmax(r + .31, fmin(h - r * .33, y));
    unsigned moon = mix(0xfaf8ff, 0x443083, light);
    if (night) {
        radiance(x, y, r * 1.78, 0xc3acff, .26 + .1 * drift);
        for (int i = 0; i < 6; i++) {
            double xx = (i + .63) * w / 6., yy = h * (.18 + fmod(.39 * i, .45));
            double f = spaceForDetail(xx, w, s) * ease((h * .65 - yy) / 2.);
            if (fabs(x - xx) < r + .4 || f < .04) {
                continue;
            }
            double twinkle = .5 + .5 * cos(angle * 2 + i * 1.49);
            if (i % 3 == 0) {
                glint(xx, yy, .92 + .67 * twinkle, moon, f * (.64 + .34 * twinkle));
            } else {
                dot(xx, yy, (.31 + .29 * twinkle) * f, moon);
            }
        }
        // The cut-out of the moon reveals the actual sky gradient.
        if (!s.wide && s.state != Idle) {
            crescent(x, y, r, moon);
        }
        shade(ridge(w, h, .88, .53, .85), 105, alphaColor(0x8580dc, .51), alphaColor(0x6562cc, .26),
              alphaColor(0x29285e, .19));
        [alphaColor(mix(0x5362c3, 0x453cbf, light), .26) setFill];
        [dune(w, h, h * .91, 1.3, -.13) fill];
        return;
    }
    unsigned sun = evening ? mix(0xffe6be, 0xc73a28, light) : mix(0xfff9df, 0x0c68bd, light);
    radiance(x, y, r * 2.7, evening ? 0xff7c53 : 0x8cddff, .23 + .08 * drift);
    if (!s.wide) {
        dot(x, y, r, sun);
    }
    if (evening) {
        double horizon = h * .72;
        unsigned sea = mix(0x994460, 0xff9473, light);
        shade(box(0, horizon, w, h - horizon, 0), 94, alphaColor(sea, .73), alphaColor(sea, .52),
              alphaColor(0x652452, .35));
        double length = MIN(2.4, .74 * r);
        for (int j = 0; j < 2; j++) {
            double ripple = .44 * sin(angle + j * 3);
            double center = x + ripple, yy = horizon + .45 + j * 1.45;
            line(center - length, yy, center + length, yy, .68, sun);
            length *= .48;
        }
        NSBezierPath *cape = path();
        [cape moveToPoint:PT(0, h * .53)];
        [cape lineToPoint:PT(w * .19, h * .61)];
        [cape lineToPoint:PT(w * .43, h * .79)];
        [cape lineToPoint:PT(0, h * .79)];
        [cape closePath];
        [alphaColor(mix(0xff8c78, 0x9d3340, light), .5) setFill];
        [cape fill];
    } else {
        unsigned cloud = mix(0xeeffff, 0x369ada, light);
        if (!s.wide) {
            double cx = 2.36 + .84 * drift, cy = h * .36;
            NSBezierPath *p = box(cx - 2.78, cy, 5.55, 1.28, .64);
            [p appendBezierPathWithOvalInRect:NSMakeRect(cx - 1.61, cy - 1.53, 2.9, 2.74)];
            [p appendBezierPathWithOvalInRect:NSMakeRect(cx + .45, cy - .48, 1.91, 1.67)];
            [alphaColor(cloud, .79) setFill];
            [p fill];
        }
        shade(dune(w, h, h * .82, h * .156, .048 * drift), 77, alphaColor(0x53bceb, .49), alphaColor(0x3878d2, .37),
              alphaColor(0x3458bb, .15));
    }
}
static void vignette(Look s, BOOL right, BOOL dark);

static void sky(Look s, double w, double h, double fraction, unsigned glass, unsigned ink, double light)
{
    double wave = sin(s.phase * 2 * M_PI), elapsed = s.state == Timed ? 1. - fraction : .43 + .13 * wave;
    const unsigned zenith[ThemeCount] = {0x29468e, 0x633fda, 0x218eee, 0x9d285d, 0x1e897b, 0,
                                         0x564ec1, 0x0b66cc, 0x9b256a, 0xdd5e33, 0x4320ac, 0x3f57a4,
                                         0x465b7b, 0x55ad97, 0x733354, 0x244954, 0x68c8ef, 0xcdbaa2};
    const unsigned horizon[ThemeCount] = {0x679ffc, 0xcb76f6, 0x82e0ff, 0xff922c, 0x9bcc44, 0,
                                          0x41e0bb, 0x30dccf, 0xffb3b0, 0xffc15e, 0xff9aff, 0xed9965,
                                          0x7f9bbb, 0xcdf0d0, 0xff806e, 0xf3b371, 0xc5eff9, 0xf0e3c9};
    double mist = .125 + .032 * wave + .04 * s.hover;
    if (s.theme == Sunset || s.theme == Dawn) {
        mist *= .6;
    }
    shade(box(0, 0, w, h, 0), 98, color(mix(glass, zenith[s.theme], mist + .07)),
          color(mix(glass, horizon[s.theme], mist * .56)), color(mix(glass, horizon[s.theme], mist + .08)));
    switch (s.theme) {
    case Winter:
        winterSky(s, w, h, elapsed, light, ink);
        break;
    case Forest:
        forestSky(s, w, h, elapsed, light);
        break;
    case Night:
    case Dawn:
    case Sunset:
        orbitSky(s, w, h, elapsed, light);
        break;
    case Aurora:
    case Ocean:
    case Sakura:
    case Dunes:
    case Cosmos:
    case City:
    case Rain:
    case Koi:
    case Vinyl:
    case Rail:
    case Balloon:
    case Ink:
        if (s.wide) {
            double sweep = .09 * wave;
            shade(dune(w, h, h * .85, h * .14, sweep), 78, alphaColor(zenith[s.theme], .43),
                  alphaColor(horizon[s.theme], .19), alphaColor(horizon[s.theme], .6));
        } else {
            // Reserve the middle for the clock or the loop. The motifs stay
            // outside it even when the active display changes polarity.
            CGContextRef c = NSGraphicsContext.currentContext.CGContext;
            CGFloat width = w * lerp(.33, .25, stateWeight(s, Endless));
            for (int side = 0; side < 2; side++) {
                CGContextSaveGState(c);
                CGContextTranslateCTM(c, side ? w : 0, 0);
                CGContextScaleCTM(c, (side ? -width : width) / 18, h / 18);
                CGContextClipToRect(c, CGRectMake(0, 0, 18, 18));
                CGContextSetAlpha(c, .81 - 2.9 * s.display * (1 - s.display));
                CGContextBeginTransparencyLayer(c, NULL);
                vignette(s, side, light < .5);
                CGContextEndTransparencyLayer(c);
                CGContextRestoreGState(c);
            }
        }
        break;
    case Glass:
    case ThemeCount:
        break;
    }
}

static void symbol(Look s, double x, double y, double h, unsigned ink, unsigned bg)
{
    double wave = cos(s.phase * M_PI * 2);
    double transition = 4 * s.display * (1 - s.display);
    double r = fmin(4.5, h * .38);
    switch (s.state) {
    case Endless: {
        double a = (s.wide ? 7.1 : 6.02) - .32 * s.lid + s.hover * .32 - (s.warning ? 1.45 : 0);
        double b = 3.09 + .10 * wave - .56 * s.lid;
        NSBezierPath *p = path();
        [p moveToPoint:PT(x, y)];
        for (int k = -1; k <= 1; k += 2) {
            [p curveToPoint:PT(x + k * a, y)
                controlPoint1:PT(x + k * .54 * a, y - 1.42 * b)
                controlPoint2:PT(x + k * a, y - 1.29 * b)];
            [p curveToPoint:PT(x, y)
                controlPoint1:PT(x + k * a, y + 1.29 * b)
                controlPoint2:PT(x + k * .54 * a, y + 1.42 * b)];
        }
        [p closePath];
        double width = 1.69 - .11 * s.lid;
        [alphaColor(bg, .74 + .26 * transition) setStroke];
        p.lineWidth = width + .94 + .52 * transition;
        [p stroke];
        stroke(p, width, ink);
        if (!s.opaqueGlass) {
            double t = s.phase * 2 * M_PI;
            double dx = sin(t), dy = sin(2 * t);
            double tx = a * cos(t), ty = 2 * b * cos(2 * t), d = 1.54 / hypot(tx, ty);
            double px = x + a * dx, py = y + b * dy;
            unsigned accent = mix(tint(s.theme, s.dark), tint(s.theme, !s.dark), s.display);
            if (s.theme == Glass) {
                accent = mix(0x9acaee, 0x4460a6, s.dark ? s.display : 1. - s.display);
            }
            line(px - d * tx, py - d * ty, px + d * tx, py + d * ty, width * .82,
                 mix(ink, accent, .83 + .17 * s.hover));
        }
        break;
    }
    case Timed: {
        r += .29 * s.hover * (1 - s.lid);
        NSBezierPath *dial = [NSBezierPath bezierPathWithOvalInRect:NSMakeRect(x - r, y - r, 2 * r, 2 * r)];
        stroke(dial, 2.48, bg);
        stroke(dial, 1.26, ink);
        NSBezierPath *hands = path();
        [hands moveToPoint:PT(x, y - r * .6)];
        [hands lineToPoint:PT(x, y)];
        [hands lineToPoint:PT(x + .5 * r, y + r * .3)];
        if (transition > 0) {
            stroke(hands, 1.94 * transition, bg);
        }
        stroke(hands, 1, ink);
        // A reflection travels along the rim. Only the base shows remaining time.
        double angle = 2 * M_PI * s.phase;
        unsigned rim = mix(tint(s.theme, s.dark), tint(s.theme, !s.dark), s.display);
        dot(x + r * sin(angle), y - r * cos(angle), .87 + s.hover * .24, rim);
        break;
    }
    case Process: {
        x += .65 * (s.hover - wave);
        NSBezierPath *p = path();
        [p moveToPoint:PT(x - r * .7, y - r)];
        [p lineToPoint:PT(x + r, y)];
        [p lineToPoint:PT(x - r * .7, y + r)];
        [p closePath];
        if (transition > 0) {
            stroke(p, 1.65 * transition, bg);
        }
        fill(p, ink);
        break;
    }
    case Idle: {
        double drift = .82 * wave;
        dot(x, y + drift, r, ink);
        dot(x + (.38 + .13 * s.hover) * r, y + drift - r * .26, .85 * r, bg);
        glint(x + 4.4, y - 2.7 - drift, 1.24 + .51 * wave + .34 * s.hover, tint(s.theme, s.dark), .92);
        break;
    }
    case Pause:
        for (int i = -1; i <= 1; i += 2) {
            fill(box(x + i * 2.35 - 1.35, y - r, 2.7, r * 2, .88), ink);
        }
        break;
    case Waiting:
        for (int i = 0; i < 3; i++) {
            dot(x + (i - 1) * 4.7, y, 1.14 + .47 * cos(s.phase * M_PI * 2 - i * 2), ink);
        }
        break;
    case Fail:
        line(x - 3.1, y - 3.1, x + 3.1, y + 3.1, 1.9, ink);
        line(x - 3.1, y + 3.1, x + 3.1, y - 3.1, 1.9, ink);
        break;
    case Restore: {
        NSBezierPath *p = path();
        [p appendBezierPathWithArcWithCenter:PT(x, y) radius:3.72 startAngle:155 endAngle:460];
        stroke(p, 1.64, ink);
        line(x - 3.71, y + 1, x - 4.18, y - 2.15, 1.56, ink);
        line(x - 3.71, y + 1, x - .6, y - .18, 1.56, ink);
        break;
    }
    }
}

// The countdown consumes the bottom edge without adding an extra bar.
static void finishRim(Look s, NSRect body, unsigned ink, unsigned paper)
{
    double x = NSMidX(body), half = s.wide ? 19 : 14.25;
    double top = 17.5;
    double bottom = 19.65;
    NSBezierPath *base = path();
    [base moveToPoint:PT(x - half, top)];
    [base lineToPoint:PT(x + half, top)];
    [base curveToPoint:PT(x + half - 2.85, bottom)
         controlPoint1:PT(x + half, top + 1.39)
         controlPoint2:PT(x + half - 1.08, bottom)];
    [base lineToPoint:PT(x - half + 2.85, bottom)];
    [base curveToPoint:PT(x - half, top)
         controlPoint1:PT(x - half + 1.08, bottom)
         controlPoint2:PT(x - half, top + 1.39)];
    [base closePath];
    // With the lid down, its front edge shares the screen's light without
    // drawing any glow above the cover. The timer still uses the entire base.
    unsigned baseInk = mix(ink, paper, .37 * s.lid * (1 - s.display));
    fill(base, baseInk);
    fill(box(x - 2.65, top, 5.3, 1.06, .53), paper);
    if (s.state == Timed && s.fraction < 1) {
        [NSGraphicsContext saveGraphicsState];
        [base addClip];
        fill(box(x + half * (2 * s.fraction - 1), top, 2 * half * (1 - s.fraction), 3, 0), mix(baseInk, paper, .51));
        [NSGraphicsContext restoreGraphicsState];
    }
}

// Place the power condition inside the left edge of the same plane. It
// follows the hinge, leaving the central glyph, warning and timer untouched.
static void powerBolt(Look s, double w, double h, unsigned ink, unsigned paper)
{
    if (s.mains <= 0 || h < 1) {
        return;
    }
    double width = w * .5 - (s.wide ? 8.05 : 5.85);
    double x = width * .5 + .51 * s.lid;
    double y = h * .5 + .18 * s.lid;
    double a = MIN(3.55, width * .415) * (.65 + .35 * s.mains);
    double b = MIN(h * .465, s.wide ? 5.15 : 4.77) * (.65 + .35 * s.mains);
    NSBezierPath *bolt = path();
    [bolt moveToPoint:PT(x + .59 * a, y - b)];
    [bolt lineToPoint:PT(x - a, y + .23 * b)];
    [bolt lineToPoint:PT(x - .22 * a, y + .23 * b)];
    [bolt lineToPoint:PT(x - .59 * a, y + b)];
    [bolt lineToPoint:PT(x + a, y - .23 * b)];
    [bolt lineToPoint:PT(x + .22 * a, y - .23 * b)];
    [bolt closePath];
    [alphaColor(ink, .95 * s.mains) setFill];
    [box(-2, -.5, width + 2, h + 1, MIN(1.7, h * .3)) fill];
    [alphaColor(paper, s.mains) setFill];
    [bolt fill];
}

// The menu bar reserves the same width for a countdown and a panorama.
// Paint into the two side margins only. Mirror the local coordinates so
// the hills meet the laptop at the same height on both sides.
static NSBezierPath *bank(double left, double ridge, double foot, double sway)
{
    NSBezierPath *p = path();
    [p moveToPoint:PT(1, left)];
    [p curveToPoint:PT(20, foot) controlPoint1:PT(7 + sway, ridge) controlPoint2:PT(13 + sway, ridge)];
    [p lineToPoint:PT(20, 18)];
    [p curveToPoint:PT(1, left) controlPoint1:PT(10, 18.3) controlPoint2:PT(5, 17.4)];
    [p closePath];
    return p;
}

static void snowBanks(Look s, BOOL right, double angle, unsigned frost)
{
    double sway = sin(angle + right);
    double snow = s.state == Timed ? 3.8 * (1 - s.fraction) : 0;
    unsigned ice = s.dark ? 0x8dbdff : 0x3260b0;
    shade(bank(16, (right ? 11 : 8.8) - snow * .6, 15 - snow, sway), 13, alphaColor(ice, .03), alphaColor(ice, .56),
          alphaColor(ice, .42));
    if (right) {
        pine(7, 16.3, 5.4, 8.4, .32 * sway, ice, .87);
        pine(11.9, 16.15, 8.3, 12.77, .32 * sway, ice, .91);
        pine(11.91, 13.7, 7.36, 10.32, .32 * sway, frost, .86);
    }
    shade(bank(16.6, (right ? 14.1 : 13.12) - snow, 12.12 - snow, sway * 2), 8, alphaColor(frost, 0),
          alphaColor(frost, .63), alphaColor(frost, .85));
    for (int i = 0; i < 6; i++) {
        double f = fmod((i * 5 % 6) / 6. + s.phase * (1 + i % 2) + (right ? .41 : 0), 1.);
        double x = 3 + (i * 5 % 6) * 2.5 + 1.37 * sin(angle + .78 * i);
        double y = 1 + f * 14.5;
        double r = (.56 + .17 * (i % 3) + .21 * s.hover);
        double opacity = sin(f * M_PI);
        if (i == 2 || i == 5) {
            glint(x, y, r * 1.94, frost, opacity);
        } else {
            [alphaColor(frost, opacity) setFill];
            [[NSBezierPath bezierPathWithOvalInRect:NSMakeRect(x - r, y - r, 2 * r, 2 * r)] fill];
        }
    }
}

static void grove(Look s, BOOL right, double angle)
{
    unsigned mint = s.dark ? 0x95e2b2 : 0x146c4a;
    unsigned fern = s.dark ? 0x3eaf98 : 0x29816b;
    unsigned light = s.dark ? 0xf0ffb3 : 0x519424;
    double wind = sin(angle);
    shade(bank(16, 14, 10.8, wind), 8, alphaColor(fern, .04), alphaColor(fern, .68), alphaColor(mint, .63));
    for (int i = 0; i < 3; i++) {
        double x = 6.9 + i * 4.25;
        double h = right ? 5.2 + i * 1.9 : 7 + (i == 1 ? 6 : i);
        pine(x, 16.9 - i * .65, h * .71, h, .6 * sin(angle + .3 * i), i == 1 ? mint : fern, .82);
    }
    for (int i = 0; i < 2; i++) {
        double a = angle + .67 * right + 2.6 * i;
        double x = 7.6 + 6.6 * i + 2.22 * cos(a), y = (right ? 4.7 : 8.2) + 2.3 * sin(a);
        double glow = .5 + .5 * cos(a);
        if (s.state == Timed) {
            glow = .32 * glow + .93 * (1 - s.fraction);
        }
        radiance(x, y, 3.8, light, .61 * glow);
        dot(x, y, .44 + .65 * glow, light);
    }
}

static void horizons(Look s, BOOL right, double angle)
{
    BOOL night = s.theme == Night, sunset = s.theme == Sunset;
    double drift = sin(angle);
    unsigned ice = s.dark ? 0xf6faff : 0x254872;
    unsigned back = night    ? (s.dark ? 0x9c88ef : 0x6853bb)
                    : sunset ? (s.dark ? 0xff927a : 0xbf5543)
                             : (s.dark ? 0x83ccff : 0x348bce);
    unsigned peak = night    ? (s.dark ? 0xc0adff : 0x513990)
                    : sunset ? (s.dark ? 0xffcf9a : 0x972d44)
                             : (s.dark ? 0xbfe9ff : 0x3479ae);
    if (right) {
        double x = 10.3 - 1.05 * drift;
        double y = (sunset ? 10.3 : 7.1) + (sunset ? 1.45 : .9) * cos(angle) - s.hover;
        if (s.state == Timed) {
            // With digits hidden, the sun or moon moves in the margin instead of the display.
            y = lerp(5.3, 13.5, sunset ? 1 - s.fraction : s.fraction) + .65 * cos(angle) - .6 * s.hover;
        }
        double r = night ? 3.64 : 3.28;
        unsigned hue = night    ? (s.dark ? 0xf7ecff : 0x47377e)
                       : sunset ? (s.dark ? 0xffdc9e : 0xe45832)
                                : (s.dark ? 0xfff8de : 0x227bd7);
        radiance(x, y, 7.8, back, .55 + .13 * drift);
        if (night) {
            if (s.state != Idle) {
                crescent(x, y, r, hue);
            }
        } else {
            dot(x, y, r, hue);
        }
    } else if (!sunset && !night) {
        double x = 10.8 + 2.55 * drift, y = 8.3 + cos(angle) * .48;
        fill(box(x - 5.3, y - 1.3, 11.3, 2.55, 1.28), ice);
        dot(x + .25, y - 1.5, 2.72, ice);
        dot(x - 2.67, y - 1.07, 1.6, ice);
    }
    if (night) {
        for (int i = 0; i < (right ? 1 : 3); i++) {
            double t = .5 + .5 * cos(angle * 2 + i * 2.66);
            glint(5.2 + 4.8 * i, i == 1 ? 4.39 : 8.4, .89 + 1.19 * t, ice, .61 + .39 * t);
        }
    }
    if (sunset && right) {
        shade(bank(16.8, 13.17, 13.05, drift), 6, alphaColor(back, .02), alphaColor(back, .67),
              alphaColor(back, .8));
        line(6.7 + drift, 13.37, 11.7 + drift, 13.37, .81, peak);
        line(8 - drift, 15.1, 10.3 - drift, 15.1, .72, peak);
        return;
    }
    NSBezierPath *p = path();
    [p moveToPoint:PT(1, 16)];
    [p lineToPoint:PT(8.5, right ? 13.5 : (sunset ? 8.82 : 11.71))];
    [p lineToPoint:PT(11.5, 13.12)];
    [p lineToPoint:PT(20, right ? 11.27 : 8.8)];
    [p lineToPoint:PT(20, 17.5)];
    [p closePath];
    shade(p, 15, alphaColor(back, 0), alphaColor(back, .69), alphaColor(back, .88));
    shade(bank(17.2, 15.9, 12.3, drift), 5, alphaColor(peak, .04), alphaColor(peak, .55), alphaColor(peak, .87));
}

static void refraction(Look s, BOOL right, double angle, unsigned ink)
{
    unsigned blue = s.dark ? 0x86cfff : 0x226cc3;
    unsigned lilac = s.dark ? 0xd4b2ff : 0x8550bd;
    double wave = cos(angle + 1.77 * right);
    double crest = 8.5 + wave * 2.7;
    NSBezierPath *p = path();
    [p moveToPoint:PT(1, 13)];
    [p curveToPoint:PT(20, 6) controlPoint1:PT(8, 19.5) controlPoint2:PT(13, crest)];
    [p lineToPoint:PT(20, 17)];
    [p curveToPoint:PT(1, 13) controlPoint1:PT(14, 18.7) controlPoint2:PT(7, 17.1)];
    [p closePath];
    shade(p, 32, alphaColor(lilac, .04), alphaColor(blue, .64), alphaColor(ink, .55));
    NSBezierPath *edge = path();
    [edge moveToPoint:PT(4, 14.2)];
    [edge curveToPoint:PT(20, 11.2) controlPoint1:PT(10, 17.3) controlPoint2:PT(15, 9 + wave * 5)];
    [alphaColor(ink, .61) setStroke];
    edge.lineWidth = .82;
    [edge stroke];
    double x = 10 + wave * 3.2, y = 7.3 + 1.66 * sin(angle);
    if (s.state == Timed) {
        x = lerp(5, 14, right ? s.fraction : 1 - s.fraction) + wave;
    }
    radiance(x, y, 4.2, lilac, .47);
    glint(x, y, 1.8 + wave * .6 + s.hover * .47, ink, .96);
}

// The same 18-point scenes are drawn beside the open panorama and, at a
// smaller scale, in the two free corners of the countdown. All motion is
// periodic in phase; timer progress is independent of the animation clock.
static void polarLights(BOOL right, BOOL dark, double angle, double elapsed)
{
    unsigned mint = dark ? 0x7dffdc : 0x00826f, blue = dark ? 0x7791ff : 0x4243ba;
    double wind = sin(angle + .91 * right);
    for (int i = 0; i < 2; ++i) {
        double y = 11 + i * 2 - elapsed * 5 + wind * (i ? 1.36 : 1.13);
        NSBezierPath *veil = path();
        [veil moveToPoint:PT(1, 13 - i)];
        [veil curveToPoint:PT(20, 8.6 + wind) controlPoint1:PT(7, y - 8) controlPoint2:PT(11, y + 7)];
        [veil lineToPoint:PT(19, 3.2)];
        [veil curveToPoint:PT(1, 13 - i) controlPoint1:PT(9, -1) controlPoint2:PT(3, 5)];
        [veil closePath];
        shade(veil, 87, alphaColor(blue, .01), alphaColor(i ? mint : blue, .29), alphaColor(mint, .93));
    }
    shade(ridge(20, 17.7, .93, right ? .72 : .62, right ? .56 : .69), 7, alphaColor(blue, 0), alphaColor(blue, .84),
          alphaColor(mint, .81));
    glint(right ? 5 : 14, 4.7 - .91 * wind, 1.35 + .38 * wind, dark ? 0xf4ffff : 0x154170, .88);
}

static void regatta(BOOL right, BOOL dark, double angle, double elapsed)
{
    unsigned water = dark ? 0x40dbec : 0x0777ae, foam = dark ? 0xb9fbff : 0x00646c;
    double wind = sin(angle + .78 * right);
    double tide = 3.2 * elapsed + .34 * sin(2 * angle + .78 * right);
    if (right) {
        double x = 7.6 + elapsed * 4.65 + wind * 1.04, y = 13 - tide + .58 * cos(angle);
        NSBezierPath *sail = path();
        [sail moveToPoint:PT(x, y - 8)];
        [sail lineToPoint:PT(x, y - .98)];
        [sail lineToPoint:PT(x - 4.36, y - 1)];
        [sail closePath];
        fill(sail, dark ? 0xf4fcff : 0x14648e);
        sail = path();
        [sail moveToPoint:PT(x + .82, y - 6.5)];
        [sail lineToPoint:PT(x + 4.25, y - .98)];
        [sail lineToPoint:PT(x + .82, y - .98)];
        [sail closePath];
        fill(sail, water);
        line(x - 4, y + .24, x + 3.85, y + .24, 1.34, foam);
    } else {
        for (int i = 0; i < 2; ++i) {
            double x = 6.2 + i * 5.8 + wind, y = 7.1 - i * 2.8 - elapsed * 1.1 + .68 * cos(angle);
            line(x - 1.7, y - .83, x, y, .88, foam);
            line(x, y, x + 1.61, y - .96, .88, foam);
        }
    }
    shade(bank(15, 11 - tide - 1.41 * wind, 13 - tide, 3 * wind), 8, alphaColor(water, .02), alphaColor(water, .71),
          alphaColor(water, .81));
    shade(bank(16, 16.8 - tide + 1.34 * wind, 12.6 - tide, -2 * wind), 0, alphaColor(foam, .04),
          alphaColor(foam, .69), alphaColor(foam, .92));
    line(7.46 - 2 * wind, 15.77 - .57 * tide, 10.38 - 2 * wind, 15.77 - .57 * tide, .74, foam);
}

static void cherryBloom(Look s, BOOL right, BOOL dark, double angle, double elapsed)
{
    unsigned blush = dark ? 0xffc7dc : 0xab2366, rose = dark ? 0xff7bb3 : 0xd95173;
    double breeze = sin(angle + 1.42 * right);
    if (!right) {
        NSBezierPath *sprig = path();
        [sprig moveToPoint:PT(1.7, 16.4)];
        [sprig curveToPoint:PT(17.7, 4.5) controlPoint1:PT(5.5, 6.8) controlPoint2:PT(11, 12.1 + breeze)];
        [sprig moveToPoint:PT(7, 10.1)];
        [sprig lineToPoint:PT(8.7, 5 + breeze)];
        stroke(sprig, 1.13, dark ? 0xec94b8 : 0x953054);
    }
    int blooms = right ? 1 : 2;
    for (int i = 0; i < blooms; i++) {
        double x = right ? 12.6 : (i ? 7.66 : 13.72);
        double y = (right ? 13.52 : i ? 5.83 : 8.28) + .71 * breeze;
        double r = (i ? 1.37 : 1.8) + .58 * elapsed;
        NSBezierPath *flower = path();
        for (int petal = 0; petal < 5; petal++) {
            double a = .44 + .16 * breeze + petal * 2 * M_PI / 5;
            [flower appendBezierPathWithOvalInRect:NSMakeRect(x + r * (cos(a) - .74), y + r * (sin(a) - .74),
                                                              1.48 * r, 1.48 * r)];
        }
        shade(flower, 71, color(blush), color(blush), color(rose));
        dot(x, y, .58 * r, dark ? 0xac3865 : 0xffe6d9);
    }
    for (int i = 0; i < 3; i++) {
        double f = fmod(s.phase + i / 3. + .17 * right, 1.);
        double x = 5.6 + i * 4.2 + 2.3 * sin(angle + i), y = f * 16;
        double size = (.84 + .47 * elapsed) * sin(M_PI * f);
        line(x - size * .39, y - size * .29, x + size * .39, y + size * .29, .15 + 1.23 * size,
             i % 2 ? rose : blush);
    }
}

static void desert(BOOL right, BOOL dark, double angle, double elapsed)
{
    unsigned sand = dark ? 0xffd294 : 0xb8660c, ochre = dark ? 0xf49462 : 0x99392a;
    double wind = sin(angle + right * 1.26), lift = 4.36 * elapsed;
    if (!right) {
        double sun = 6.1 + 6.41 * elapsed + .62 * cos(angle);
        radiance(10.3, sun, 7.4, sand, .37);
        dot(10.3, sun, 3.84, dark ? 0xffe4ae : 0xeb8130);
    }
    double peak = right ? 6.65 : 10.6;
    shade(bank(16.6, peak - lift, 15.87, 2.8 * wind), 7, alphaColor(ochre, .07), color(ochre), color(sand));
    shade(bank(16.71, 16.44, 9.83 - lift + wind, -2.13 * wind), 8, alphaColor(sand, .08), alphaColor(sand, .9),
          color(sand));
    if (right) {
        // The palm stays rooted while the wind passes through its crown.
        const unsigned leaf = dark ? 0xffe6b9 : 0x7d3527;
        double x = 10.1 + .68 * wind, y = 5.34 + .29 * cos(angle);
        NSBezierPath *palm = path();
        [palm moveToPoint:PT(7.8, 13.35)];
        [palm curveToPoint:PT(x, y) controlPoint1:PT(9.66, 10.32) controlPoint2:PT(x, 7.7)];
        [palm curveToPoint:PT(x - 5.5, y - .6) controlPoint1:PT(x - 1.65, y - 2.25) controlPoint2:PT(x - 4.3, y - 2.32)];
        [palm moveToPoint:PT(x, y)];
        [palm curveToPoint:PT(x - 4.1, y + 2.81) controlPoint1:PT(x - 2.9, y) controlPoint2:PT(x - 3.78, y + .98)];
        [palm moveToPoint:PT(x, y)];
        [palm curveToPoint:PT(x + 2.22, y - 3.37) controlPoint1:PT(x, y - 1.81) controlPoint2:PT(x + .81, y - 2.74)];
        [palm moveToPoint:PT(x, y)];
        [palm curveToPoint:PT(x + 5.25, y) controlPoint1:PT(x + 1.84, y - 1.74) controlPoint2:PT(x + 3.66, y - 1.64)];
        [palm moveToPoint:PT(x, y)];
        [palm curveToPoint:PT(x + 3.29, y + 3.37) controlPoint1:PT(x + 2.08, y) controlPoint2:PT(x + 3.1, y + 1.2)];
        stroke(palm, 1.14, leaf);
    }
}

static void orbit(BOOL right, BOOL dark, double angle, double elapsed)
{
    unsigned halo = dark ? 0xffceff : 0x6a2fad, blue = dark ? 0x9084fa : 0x4544b8;
    double drift = sin(angle);
    if (right) {
        double x = 9.45 + .48 * drift, y = 11.71 - 6.38 * elapsed + .55 * cos(angle);
        radiance(x, y, 7.2, blue, .52);
        NSBezierPath *ring = path();
        [ring moveToPoint:PT(x - 7.3, y - 2.1)];
        [ring curveToPoint:PT(x + 7.3, y + 2.1)
             controlPoint1:PT(x - 5.8, y - 5.2)
             controlPoint2:PT(x + 8.1, y - .42)];
        stroke(ring, .84, blue);
        shade([NSBezierPath bezierPathWithOvalInRect:NSMakeRect(x - 4.2, y - 4.2, 8.4, 8.4)], 114, color(halo),
              color(dark ? 0xc495ff : 0x9a60d1), color(blue));
        NSBezierPath *near = path();
        [near moveToPoint:PT(x - 7.3, y - 2.1)];
        [near curveToPoint:PT(x + 7.3, y + 2.1)
             controlPoint1:PT(x - 8.1, y + .42)
             controlPoint2:PT(x + 5.8, y + 5.2)];
        stroke(near, 1.22, halo);
    } else {
        for (int i = 0; i < 4; i++) {
            double pulse = .5 + .5 * sin(angle + i * 1.37);
            glint(4.2 + i * 3.62, i % 2 ? 11.28 + i : 8.7 - i * 2, 1.22 + 1.11 * pulse + .52 * elapsed, halo,
                  .66 + .34 * pulse);
        }
        double x = 7.82 + drift * 3 + 4.31 * elapsed, y = 10.6 - 4.62 * elapsed - .8 * cos(angle);
        radiance(x, y, 5.3, blue, .59);
        dot(x, y, 1.18, blue);
    }
}

static void skyline(BOOL right, BOOL dark, double angle, double elapsed)
{
    unsigned steel = dark ? 0x819ccf : 0x294676, neon = dark ? 0xffdb94 : 0xffba57;
    const int height[] = {5, 8, 13, 9, 12, 6};
    for (int i = 0; i < 4; ++i) {
        double x = 2.1 + 4.22 * i;
        double h = height[i + (right ? 2 : 0)];
        unsigned wall = mix(steel, dark ? 0x35548f : 0x152340, (i % 2) * .52);
        if (h == 13) {
            line(x + 1.9, 17.1 - h, x + 1.9, 1.93, .89, steel);
            dot(x + 1.9, 1.93, .63, neon);
        }
        fill(box(x, 17.61 - h, 3.97, h, .39), wall);
        for (int j = 0; j < (int)h / 3; ++j) {
            double pulse = .5 + .5 * cos(angle + i + 2.88 * j);
            double b = ease(1.76 * elapsed + .41 * pulse - .18 * ((i * 3 + j * 2 + right) % 7));
            fill(box(x + .87, 18.89 - h + 2.77 * j, 2.14, 1.22, .19), mix(wall, neon, b));
        }
    }
    double train = 6 + 3.06 * sin(angle + right * 1.19) + 6.42 * elapsed;
    line(train - 2.3, 17.06, train + 2.3, 17.06, .85, neon);
}

// Shapes and timing share the 18 pt coordinate space used by the earlier motifs.
static double phaseOffset(double phase, double offset)
{
    double t = phase + offset;
    return t - floor(t);
}

static NSBezierPath *oval(double x, double y, double rx, double ry)
{
    return [NSBezierPath bezierPathWithOvalInRect:NSMakeRect(x - rx, y - ry, 2 * rx, 2 * ry)];
}

static void rainScene(Look s, BOOL right, BOOL dark, double elapsed)
{
    const unsigned cloud = dark ? 0x557198 : 0x394f71;
    const unsigned water = dark ? 0xa4c5ea : 0x456b92;
    const double surface = 16.4 - 2.45 * elapsed;
    shade(bank(17, 7.5, 6, 0), 16, alphaColor(cloud, .02), alphaColor(cloud, .60), alphaColor(cloud, .79));
    [alphaColor(water, .36) setFill];
    [oval(10, surface, 8.5, 1.65) fill];
    for (int i = 0; i < 3; ++i) {
        double t = phaseOffset(s.phase * 2, i / 3. + .19 * right);
        double radius = 1.7 + 4.65 * t;
        [alphaColor(water, .82 * sin(M_PI * t)) setStroke];
        NSBezierPath *ring = oval(4.8 + i * 4.1, surface + .12 * i, radius, .29 * radius);
        ring.lineWidth = .58;
        [ring stroke];
    }
    for (int i = 0; i < 5; ++i) {
        double t = phaseOffset(s.phase * 3, .37 * i + .21 * right);
        double x = 5.2 + i * 2.83 - 2.3 * t, y = 1.4 + (surface - 2.9) * t;
        NSBezierPath *drop = path();
        [drop moveToPoint:PT(x + .9, y - 2.2)];
        [drop lineToPoint:PT(x, y)];
        [alphaColor(water, .92 * sin(M_PI * t)) setStroke];
        drop.lineWidth = .69;
        [drop stroke];
    }
    if (!right) {
        double x = 10 + .62 * sin(2 * M_PI * s.phase), y = 9.2 - .33 * sin(2 * M_PI * s.phase);
        NSBezierPath *umbrella = path();
        [umbrella moveToPoint:PT(x - 5.7, y)];
        [umbrella curveToPoint:PT(x + 5.7, y) controlPoint1:PT(x - 4.2, y - 6.7) controlPoint2:PT(x + 4.2, y - 6.7)];
        [umbrella curveToPoint:PT(x + 1.85, y + .09)
                  controlPoint1:PT(x + 4.5, y - .91) controlPoint2:PT(x + 3.22, y - .88)];
        [umbrella curveToPoint:PT(x - 1.85, y + .09)
                  controlPoint1:PT(x + .62, y - .89) controlPoint2:PT(x - .62, y - .89)];
        [umbrella curveToPoint:PT(x - 5.7, y)
                  controlPoint1:PT(x - 3.22, y - .88) controlPoint2:PT(x - 4.5, y - .91)];
        [umbrella closePath];
        NSBezierPath *handle = path();
        [handle moveToPoint:PT(x + .1, y - .1)];
        [handle lineToPoint:PT(x + .1, y + 3.5)];
        [handle curveToPoint:PT(x + 2.33, y + 3.27) controlPoint1:PT(x + .1, y + 5.18) controlPoint2:PT(x + 2.33, y + 4.91)];
        stroke(handle, .79, dark ? 0xdbebf8 : 0x28334d);
        shade(umbrella, 96, color(0xffe083), color(0xffc534), color(0xe49e1a));
        stroke(umbrella, .50, 0x9c5e1e);
    }
}

static void koiFish(double x, double y, double angle, double tail, double scale)
{
    CGContextRef ctx = NSGraphicsContext.currentContext.CGContext;
    CGContextSaveGState(ctx);
    CGContextTranslateCTM(ctx, x, y);
    CGContextRotateCTM(ctx, angle);
    CGContextScaleCTM(ctx, scale, scale);
    NSBezierPath *fish = path();
    [fish moveToPoint:PT(-3.55, .02)];
    [fish curveToPoint:PT(3.92, -.17) controlPoint1:PT(-1.92, -2.02) controlPoint2:PT(3.89, -2.14)];
    [fish curveToPoint:PT(-3.55, .02) controlPoint1:PT(4.5, 1.45) controlPoint2:PT(-.91, 2.06)];
    [fish closePath];
    NSBezierPath *fin = path();
    [fin moveToPoint:PT(-2.87, .04)];
    [fin lineToPoint:PT(-5.96, -1.53 + tail)];
    [fin lineToPoint:PT(-5.18, tail)];
    [fin lineToPoint:PT(-5.96, 1.25 + tail)];
    [fin closePath];
    fill(fin, 0xf4eee2);
    stroke(fin, .36, 0xaa5648);
    fill(fish, 0xfff7e9);
    stroke(fish, .54, 0x815b55);
    fill(oval(-.64, -.42, 1.22, .78), 0xcd4538);
    fill(oval(1.87, .54, .88, .56), 0xe86452);
    dot(3.13, -.34, .31, 0x483633);
    CGContextRestoreGState(ctx);
}

static void koiPond(BOOL right, BOOL dark, double angle, double elapsed)
{
    unsigned jade = dark ? 0x65bca7 : 0x4ea18b;
    unsigned lily = dark ? 0xa3ddb6 : 0x35785f;
    shade(bank(16, 5 + elapsed * 1.7, 9.4 - elapsed * 3, sin(angle)), 11,
          alphaColor(jade, .03), alphaColor(jade, .54), alphaColor(jade, .79));
    double x = 9.76 + 3.05 * cos(angle + right * 1.6);
    double y = 8.48 + 1.85 * sin(angle + right * 1.6) - 2.5 * elapsed;
    [alphaColor(lily, .54) setStroke];
    NSBezierPath *ripple = oval(8.65, y + 1, 6.25 + .78 * cos(angle), 2.3 + .27 * sin(angle));
    ripple.lineWidth = .62;
    [ripple stroke];
    koiFish(x, y, (right ? -.22 : .17) + .36 * sin(angle + right * 1.6), .84 * sin(3 * angle), right ? .82 : 1);
    double padX = right ? 12.63 : 6.07, padY = 14.4 + .25 * cos(angle);
    fill(oval(padX, padY, 3.19, 1.17), lily);
    line(padX, padY + .15, padX - 2.17, padY + 1, .49, jade);
    if (right) {
        dot(padX - .83, padY - 1.02, .92, 0xf7949f);
        dot(padX + .71, padY - 1.06, .92, 0xf6a3b2);
        dot(padX, padY - 1.63, 1.03, 0xffffeb);
        dot(padX, padY - .86, .48, 0xffbf4b);
    }
}

static void recordPlayer(BOOL right, BOOL dark, double angle, double elapsed)
{
    unsigned rim = dark ? 0xc184a9 : 0x71304f, groove = dark ? 0x986484 : 0x77435c;
    if (!right) {
        double y = 10.12, rise = .6 + 1.6 * elapsed;
        NSBezierPath *wave = path();
        [wave moveToPoint:PT(1.38, y)];
        [wave curveToPoint:PT(8.81, y - .96 * cos(angle))
             controlPoint1:PT(4.18, y + rise * sin(2 * angle))
             controlPoint2:PT(6.26, y - 2.0 * rise * cos(angle))];
        [wave curveToPoint:PT(15.07, y + 1.78 * rise * sin(angle))
             controlPoint1:PT(10.47, y + 2.2 * rise * cos(angle))
             controlPoint2:PT(12.37, y + .14 * sin(2 * angle))];
        [wave curveToPoint:PT(20, y) controlPoint1:PT(17.37, y + 1.75 * sin(angle)) controlPoint2:PT(18.86, y)];
        [alphaColor(rim, .35) setStroke];
        wave.lineWidth = 2.75;
        [wave stroke];
        stroke(wave, .82, dark ? 0xf3a4aa : 0x9b4864);
        return;
    }
    const double x = 9.8, y = 9.2, radius = 6.85;
    fill(oval(x, y, radius, radius), 0x281821);
    stroke(oval(x, y, radius - .13, radius - .13), .66, rim);
    for (int ring = 0; ring < 3; ++ring) {
        double r = radius * (.86 - .125 * ring);
        stroke(oval(x, y, r, r), .47, groove);
    }
    const double label = 2.57;
    fill(oval(x, y, label, label), 0xf88375);
    double a = angle + .47;
    line(x + .46 * label * cos(a), y + .46 * label * sin(a),
         x + .76 * label * cos(a + .31), y + .76 * label * sin(a + .31), .91, 0xffdda4);
    dot(x, y, .49, 0x481d36);
    // One asymmetric reflection traverses the grooves so rotation is visible at 1x.
    NSBezierPath *reflection = path();
    [reflection moveToPoint:PT(x + radius * .46 * cos(a), y + radius * .46 * sin(a))];
    [reflection lineToPoint:PT(x + radius * .88 * cos(a + .28), y + radius * .88 * sin(a + .28))];
    [reflection lineToPoint:PT(x + radius * .89 * cos(a + .62), y + radius * .89 * sin(a + .62))];
    [reflection closePath];
    [alphaColor(0xffc2a8, .83) setFill];
    [reflection fill];
    double track = 3.24 + 2.21 * (1 - elapsed);
    NSBezierPath *arm = path();
    [arm moveToPoint:PT(16.05, 2.56)];
    [arm lineToPoint:PT(15.65, 6.25)];
    [arm lineToPoint:PT(x + track * .91, y + track * .414)];
    stroke(arm, 1.33, 0x4d2c44);
    stroke(arm, .78, 0xf6cbb7);
    dot(16.05, 2.56, 1.17, 0xe6a28d);
    dot(x + track * .91, y + track * .414, .61, 0xffd3a6);
}

static void railViaduct(Look s, BOOL right, BOOL dark, double elapsed)
{
    unsigned stone = dark ? 0x59818a : 0x335962, rim = dark ? 0xd1ad84 : 0xb77b5d;
    double top = 11.3;
    shade(ridge(20, 17.4, .94, .59, .66), 15,
          alphaColor(0x3b6570, .04), alphaColor(0x3b6570, .54), alphaColor(0x294952, .9));
    if (!right) {
        double sun = 6.5 + 3.6 * elapsed;
        radiance(10.2, sun, 6.64, 0xf5a85c, .58);
        dot(10.2, sun, 3.48, 0xf6bb77);
    }
    NSBezierPath *bridge = box(1.8, top, 17.04, 5.53, .9);
    for (int arch = 0; arch < 3; ++arch) {
        double x = 5.16 + 4.98 * arch;
        [bridge appendBezierPath:box(x - 1.71, top + 2.05, 3.42, 3.48, 1.51)];
    }
    bridge.windingRule = NSWindingRuleEvenOdd;
    fill(bridge, stone);
    line(2.24, top + .38, 18.39, top + .38, .79, rim);
    if (right) {
        // The train clears the edge of the vignette before the phase wraps.
        double phase = phaseOffset(s.phase, .67), x = lerp(18.25, 1, phase);
        double opacity = ease(phase / .16) * ease((1 - phase) / .16);
        CGContextRef context = NSGraphicsContext.currentContext.CGContext;
        CGContextSaveGState(context);
        CGContextSetAlpha(context, opacity);
        CGContextBeginTransparencyLayer(context, NULL);
        fill(box(x - 4.14, top - 4.34, 8.19, 3.42, 1), 0x24434d);
        fill(box(x - 3.88, top - 3.97, 4.81, 1.58, .69), 0x537178);
        fill(box(x + .47, top - 5.43, 3.24, 3.29, .34), 0x40616b);
        fill(box(x + 1.02, top - 4.99, 1.56, 1.29, .21), 0xffbf69);
        fill(box(x - 3.16, top - 5.76, 1.16, 1.85, .17), 0x2d4d55);
        line(x - 3.36, top - 5.66, x - 1.89, top - 5.66, .53, 0xb48e79);
        line(x - 3.81, top - 2.17, x + 3.62, top - 2.17, .61, 0xd99c70);
        dot(x - 3.49, top - 3.19, .62, 0xffda90);
        for (int wheel = 0; wheel < 3; ++wheel) {
            double at = x - 2.23 + 2.2 * wheel;
            dot(at, top - 1.08, .85, 0x462e37);
            dot(at, top - 1.08, .31, 0xf1ad78);
        }
        for (int puff = 0; puff < 2; ++puff) {
            double t = phaseOffset(s.phase * 2, puff * .5 + .11);
            [alphaColor(0xdac6b1, .77 * sin(M_PI * t)) setFill];
            [oval(x - 2.31 + t * 5, top - 5.42 - t * (3 + elapsed * 2), .58 + 1.12 * t, .45 + .62 * t) fill];
        }
        CGContextEndTransparencyLayer(context);
        CGContextRestoreGState(context);
    }
}

static void balloonFlight(BOOL right, BOOL dark, double angle, double elapsed)
{
    unsigned cloud = dark ? 0xd2f5ff : 0xaad7e7, shadow = dark ? 0x73c0dc : 0x64a8c3;
    for (int band = 0; band < 2; ++band) {
        double x = (band ? 10.7 : 5.4) + 1.53 * sin(angle + .83 * band + .34 * right);
        double y = 12.12 + 3.14 * band + .34 * cos(angle) + elapsed * .91;
        NSBezierPath *cloudbank = oval(x, y, 5.52 - .8 * band, 1.21);
        [cloudbank appendBezierPath:oval(x - 1.51, y - .89, 2.85 - .3 * band, 1.44)];
        fill(cloudbank, band ? shadow : cloud);
    }
    if (!right) {
        double x = 9.95 + 1.0 * sin(angle), y = 8.2 - 3.69 * elapsed + .96 * cos(angle);
        NSBezierPath *envelope = path();
        [envelope moveToPoint:PT(x - 1.68, y + 4.72)];
        [envelope curveToPoint:PT(x, y - 4.1) controlPoint1:PT(x - 8.91, y - 1.1) controlPoint2:PT(x - 4.63, y - 4.35)];
        [envelope curveToPoint:PT(x + 1.68, y + 4.72) controlPoint1:PT(x + 4.63, y - 4.35) controlPoint2:PT(x + 8.91, y - 1.1)];
        [envelope closePath];
        shade(envelope, 21, color(0xcb4945), color(0xe9735d), color(0xffb48a));
        stroke(envelope, .51, 0xa74946);
        NSBezierPath *section = path();
        [section moveToPoint:PT(x, y - 3.8)];
        [section curveToPoint:PT(x - .15, y + 4.29) controlPoint1:PT(x - 3.51, y - 2.54) controlPoint2:PT(x - 2.43, y + 1.52)];
        [section curveToPoint:PT(x, y - 3.8) controlPoint1:PT(x + 2.49, y + 1.52) controlPoint2:PT(x + 3.3, y - 2.54)];
        fill(section, 0xffbd97);
        line(x - .9, y + 4.56, x - .56, y + 6, .49, 0x845d52);
        line(x + .9, y + 4.56, x + .56, y + 6, .49, 0x845d52);
        fill(box(x - 1.14, y + 5.77, 2.28, 1.69, .34), 0x916153);
    }
}

static void inkWings(BOOL right, BOOL dark, double angle, double elapsed)
{
    unsigned ink = dark ? 0x494852 : 0x353544, wash = dark ? 0x918b88 : 0x7f7980;
    [alphaColor(0xe7d8b8, .83) setFill];
    [oval(10.2, 8.68, 8.18, 6.5) fill];
    if (right) {
        dot(10.83, 6.02 + 3.66 * elapsed, 3.2, 0xc34c3f);
    }
    fill(ridge(19, 17, .96, right ? .72 : .49, right ? .58 : .72), wash);
    fill(ridge(19, 17.58, .96, right ? .73 : .62, right ? .69 : .84), ink);
    if (!right) {
        double x = 9.2 + 1.62 * cos(angle), y = 7.52 - 2.45 * elapsed + .42 * sin(angle);
        double lift = 1.19 + 3.12 * sin(angle * 3);
        NSBezierPath *crane = path();
        [crane moveToPoint:PT(x - 4.02, y + 1.05)];
        [crane curveToPoint:PT(x + 1.42, y - .58) controlPoint1:PT(x - 2.86, y - .38) controlPoint2:PT(x, y - 1.05)];
        [crane lineToPoint:PT(x + 3.86, y - 1.28)];
        [crane lineToPoint:PT(x + 6.05, y - 1.55)];
        [crane lineToPoint:PT(x + 4.08, y - .33)];
        [crane curveToPoint:PT(x - 4.02, y + 1.05) controlPoint1:PT(x + 1.97, y + .39) controlPoint2:PT(x - .77, y + 1.74)];
        [crane moveToPoint:PT(x + .7, y + .17)];
        [crane curveToPoint:PT(x - 5.57, y - lift) controlPoint1:PT(x - .8, y - .93 - lift * .67) controlPoint2:PT(x - 4.29, y - lift - .78)];
        [crane curveToPoint:PT(x - .77, y + 1.13) controlPoint1:PT(x - 3.93, y - lift + 1.43) controlPoint2:PT(x - 2.68, y + .65)];
        [crane closePath];
        fill(crane, 0xfff8e9);
        stroke(crane, .53, ink);
        line(x - 2.96, y + 1.28, x - 5.38, y + 2.04, .50, ink);
        dot(x + 4.03, y - .89, .47, 0xc34c3f);
    }
}

static void vignette(Look s, BOOL right, BOOL dark)
{
    double angle = 2 * M_PI * s.phase;
    double elapsed = s.state == Timed ? 1. - s.fraction : .43 + .12 * sin(angle);
    switch (s.theme) {
    case Aurora:
        polarLights(right, dark, angle, elapsed);
        break;
    case Ocean:
        regatta(right, dark, angle, elapsed);
        break;
    case Sakura:
        cherryBloom(s, right, dark, angle, elapsed);
        break;
    case Dunes:
        desert(right, dark, angle, elapsed);
        break;
    case Cosmos:
        orbit(right, dark, angle, elapsed);
        break;
    case City:
        skyline(right, dark, angle, elapsed);
        break;
    case Rain:
        rainScene(s, right, dark, elapsed);
        break;
    case Koi:
        koiPond(right, dark, angle, elapsed);
        break;
    case Vinyl:
        recordPlayer(right, dark, angle, elapsed);
        break;
    case Rail:
        railViaduct(s, right, dark, elapsed);
        break;
    case Balloon:
        balloonFlight(right, dark, angle, elapsed);
        break;
    case Ink:
        inkWings(right, dark, angle, elapsed);
        break;
    default:
        break;
    }
}

static void landscapeMargins(Look s, NSRect body)
{
    const double angle = 2 * M_PI * s.phase;
    unsigned ink = s.dark ? 0xf5faff : 0x244575;
    for (int side = 0; side < 2; side++) {
        [NSGraphicsContext saveGraphicsState];
        CGContextRef context = NSGraphicsContext.currentContext.CGContext;
        if (side) {
            CGContextTranslateCTM(context, WideArtWidth, 0);
            CGContextScaleCTM(context, -1, 1);
        }
        // Keep a clear seam along the cover, also when both options are on.
        NSRect rects[] = {NSMakeRect(0, 0, NSMinX(body), 14), NSMakeRect(0, 14, 17, 4)};
        CGContextClipToRects(context, rects, 2);
        CGContextSetAlpha(context, .54 + .32 * surfaceStrength(s) + .13 * s.hover);
        CGContextBeginTransparencyLayer(context, NULL);
        switch (s.theme) {
        case Winter:
            snowBanks(s, side, angle, ink);
            break;
        case Forest:
            grove(s, side, angle);
            break;
        case Night:
        case Sunset:
        case Dawn:
            horizons(s, side, angle);
            break;
        case Glass:
            refraction(s, side, angle, ink);
            break;
        case Aurora:
        case Ocean:
        case Sakura:
        case Dunes:
        case Cosmos:
        case City:
        case Rain:
        case Koi:
        case Vinyl:
        case Rail:
        case Balloon:
        case Ink:
            vignette(s, side, s.dark);
            break;
        case ThemeCount:
            break;
        }
        CGContextEndTransparencyLayer(context);
        [NSGraphicsContext restoreGraphicsState];
    }
}

// The keyboard is visible only while the screen and the cover exchange sides.
// Its front edge stays attached to the base, even at the thinnest pose.
static void keyDeck(Look s, FoldProjection fold, unsigned ink, unsigned paper, unsigned edge)
{
    double x = NSMidX(fold.plane), half = s.wide ? 18.5 : 14;
    double top = NSMaxY(fold.plane), front = fold.front;
    if (s.lid <= 0 || s.lid >= 1 || top >= front) {
        return;
    }
    double hinge = fold.hinge, h = front - hinge;
    double inset = s.wide ? 2 : 1.55;
    NSBezierPath *deck = path();
    [deck moveToPoint:PT(x - half + inset, hinge)];
    [deck lineToPoint:PT(x + half - inset, hinge)];
    [deck lineToPoint:PT(x + half, front)];
    [deck lineToPoint:PT(x - half, front)];
    [deck closePath];
    [NSGraphicsContext saveGraphicsState];
    NSRectClip(NSMakeRect(x - half, top, 2 * half, front - top));
    unsigned metal = mix(ink, edge, .63);
    unsigned deckColor = mix(paper, metal, .4 + .55 * s.display);
    shade(deck, 89, color(mix(deckColor, paper, .51)), color(deckColor), color(mix(deckColor, metal, .14)));
    stroke(deck, .75, metal);
    if (h > 1.9) {
        NSBezierPath *keys = path();
        double cell = (half - 2.4) * .25;
        for (int row = 0; row < 2; row++) {
            for (int i = -4; i < 4; i++) {
                [keys appendBezierPath:box(x + i * cell + .28, hinge + (.19 + row * .29) * h, cell - .56, .17 * h,
                                           .25)];
            }
        }
        [alphaColor(mix(paper, edge, .04), ease((h - 1.9) * .5)) setFill];
        [keys fill];
        fill(box(x - 3.8, hinge + .75 * h, 7.6, .19 * h, .52), mix(deckColor, paper, .42));
    }
    [NSGraphicsContext restoreGraphicsState];
}

static NSBezierPath *lidPlane(NSRect frame, double radius, double taper)
{
    if (taper == 0) {
        return [NSBezierPath bezierPathWithRoundedRect:frame xRadius:radius yRadius:radius];
    }
    NSPoint rearLeft = PT(NSMinX(frame) + taper, NSMinY(frame));
    NSPoint rearRight = PT(NSMaxX(frame) - taper, NSMinY(frame));
    NSPoint frontLeft = PT(NSMinX(frame), NSMaxY(frame));
    NSPoint frontRight = PT(NSMaxX(frame), NSMaxY(frame));
    radius = MIN(radius, NSHeight(frame) / 2);
    NSBezierPath *plane = path();
    [plane moveToPoint:PT(NSMidX(frame), NSMinY(frame))];
    [plane appendBezierPathWithArcFromPoint:rearRight toPoint:frontRight radius:radius];
    [plane appendBezierPathWithArcFromPoint:frontRight toPoint:frontLeft radius:radius];
    [plane appendBezierPathWithArcFromPoint:frontLeft toPoint:rearLeft radius:radius];
    [plane appendBezierPathWithArcFromPoint:rearLeft toPoint:rearRight radius:radius];
    [plane closePath];
    return plane;
}

static void coverFinish(Look s, double w, double h, unsigned face, unsigned edge, unsigned emission)
{
    double sweep = .5 - .5 * cos(2 * M_PI * s.phase);
    unsigned metal = mix(face, tint(s.theme, s.dark), .19);
    // The compact scene is painted under the metal, so keep its motifs visible.
    double alpha = s.wide ? .94 : .48 + .08 * s.display;
    if (s.theme == Glass && !s.opaqueGlass) {
        alpha = .48 + .35 * s.display;
    }
    unsigned rear = mix(metal, emission, .22 * s.display);
    shade(box(0, 0, w, h, 0), 100, alphaColor(rear, alpha), alphaColor(face, alpha), alphaColor(metal, alpha));
    NSBezierPath *reflection = path();
    double tilt = 1 - s.lid;
    double shine = w * (.12 + .76 * sweep - .94 * tilt);
    [reflection moveToPoint:PT(shine - 2, -1)];
    [reflection lineToPoint:PT(shine + 5.2, -1)];
    [reflection lineToPoint:PT(shine - .54 * h, h + 1)];
    [reflection lineToPoint:PT(shine - 1.15 * h, h + 1)];
    [reflection closePath];
    shade(reflection, 25, alphaColor(0xffffff, .01), alphaColor(0xffffff, .13), alphaColor(0xffffff, .025));
    radiance(shine, -.18 * h, w * .28, edge, .32 + .13 * s.hover);
    // Let the light ride the leading edge of the lid. The dark seam below it
    // still belongs to the laptop silhouette in both lighting states.
    double y = h - .66;
    double notch = MIN(.7, h * .11);
    NSBezierPath *lip = path();
    [lip moveToPoint:PT(0, y)];
    [lip lineToPoint:PT(w * .5 - 4.1, y)];
    [lip curveToPoint:PT(w * .5 - 2.64, y + notch)
        controlPoint1:PT(w * .5 - 3.2, y)
        controlPoint2:PT(w * .5 - 3.37, y + notch)];
    [lip lineToPoint:PT(w * .5 + 2.64, y + notch)];
    [lip curveToPoint:PT(w * .5 + 4.1, y)
        controlPoint1:PT(w * .5 + 3.37, y + notch)
        controlPoint2:PT(w * .5 + 3.2, y)];
    [lip lineToPoint:PT(w, y)];
    unsigned metalLip = mix(edge, s.dark ? 0x263346 : 0xe9f1ff, .56);
    stroke(lip, 1.04 + .36 * s.display, mix(metalLip, emission, s.display));
}

static void DrawFoldArtwork(Look s)
{
    FoldProjection fold = projectFold(s);
    NSRect body = fold.plane;
    if (s.wide) {
        landscapeMargins(s, body);
    }
    BOOL on = hasSurface(s);
    double strength = surfaceStrength(s);
    CGFloat lit = on ? s.display : 0;
    unsigned accent = tint(s.theme, s.dark);
    unsigned paper = s.dark ? 0x0d1520 : 0xffffff;
    unsigned ink = s.dark ? 0xfbfcff : 0x0d131e;
    unsigned edge = mix(ink, accent, .32 + s.hover * .32);
    unsigned emission = mix(ink, accent, s.dark ? .15 : .34);
    // Keep the unlit cover's outline visible against the menu bar at 1x.
    unsigned bezelColor = mix(mix(edge, accent, .43), mix(edge, paper, .27), s.lid);
    unsigned rim = mix(bezelColor, emission, lit);
    unsigned idle = mix(mix(paper, ink, .68), accent, .26 + .38 * s.hover);
    unsigned empty = mix(paper, tint(s.theme, !s.dark), s.theme == Sunset || s.theme == Dawn ? .035 : .10);
    unsigned full = mix(ink, accent, (s.theme == Sunset || s.theme == Dawn ? .30 : .46) - .14 * s.hover);
    if (s.opaqueGlass) {
        empty = paper;
        full = mix(ink, accent, .2);
    }
    // Unlit metal has a visible tint even against a neutral menu bar. Light
    // changes the whole surface continuously, including the closed cover.
    unsigned metal = mix(paper, accent, s.dark ? .21 : .27);
    empty = mix(empty, metal, s.lid);
    full = mix(full, emission, .26 + .56 * s.lid);
    unsigned face = mix(paper, mix(empty, full, lit), strength);
    // Let the keyline brighten ahead of the symbol. Their contrast will
    // reverse smoothly without losing both against the same midtone.
    unsigned mark = idle;
    unsigned keyline = face;
    if (on) {
        mark = mix(mix(ink, accent, .19), mix(paper, tint(s.theme, !s.dark), .24), ease(lit / .82));
        if (lit > 0 && lit < 1) {
            keyline = mix(mix(empty, full, ease(lit / .4)), ink, .78 * sin(lit * M_PI));
        }
    }
    unsigned skyInk = mix(edge, empty, lit);
    CGFloat light = s.dark ? lit : 1 - lit;

    keyDeck(s, fold, ink, paper, edge);
    double amount = ease((s.lid - .18) / .64);
    NSRect insideFrame =
        NSInsetRect(body, lerp(1.42, .62, amount), MIN(lerp(1.31, .46, amount), NSHeight(body) * .38));
    double taper = (s.wide ? 2.45 : 1.8) * ease((s.lid - .7) / .3);
    NSBezierPath *outer = lidPlane(body, lerp(2.9, 1.13, amount), taper);
    // Give the upper metal edge more area at menu size, without moving the scene or mark.
    double upperRim = strength * MIN(lerp(.22, .72, amount), NSHeight(insideFrame) * .17) * (1 - lit);
    NSRect innerEdge = NSMakeRect(NSMinX(insideFrame), NSMinY(insideFrame) + upperRim,
                                  NSWidth(insideFrame), NSHeight(insideFrame) - upperRim);
    NSBezierPath *inside = lidPlane(innerEdge, lerp(1.85, .72, amount), taper);
    bezel(s, outer, inside, mix(idle, rim, strength));
    if (s.theme != Glass || s.opaqueGlass || !on) {
        fill(inside, face);
    } else if (strength < 1) {
        [alphaColor(face, 1 - strength) setFill];
        [inside fill];
    }
    [NSGraphicsContext saveGraphicsState];
    [inside addClip];
    NSAffineTransform *transform = NSAffineTransform.transform;
    [transform translateXBy:NSMinX(insideFrame) yBy:NSMinY(insideFrame)];
    [transform concat];
    CGFloat w = NSWidth(insideFrame), h = NSHeight(insideFrame);
    if (s.theme == Glass) {
        if (!s.opaqueGlass) {
            lens(s, w, h, face, skyInk, light);
        }
    } else if (!fold.cover || !s.wide) {
        sky(s, w, h, s.fraction, face, skyInk, light);
    }
    // Keep the landscape in every mode. A dimmed, cool surface distinguishes
    // an inactive session from a live one without losing its selected theme.
    if (strength < 1) {
        [alphaColor(face, .38 * (1 - strength)) setFill];
        NSRectFillUsingOperation(NSMakeRect(0, 0, w, h), NSCompositingOperationSourceOver);
    }
    if (fold.cover) {
        coverFinish(s, w, h, face, edge, emission);
    }
    // The reflection stays inside the face, including in the opaque fallback.
    double lightX = w * (.5 - .39 * cos(s.phase * M_PI * 2));
    double reflection = .17 + .04 * strength + .12 * s.hover + .02 * s.lid;
    radiance(lightX, h * .72, w * .29, skyInk, reflection);
    if (s.hover > 0) {
        radiance(w * s.hover, h * .16, w * .43, skyInk, .32 * sin(s.hover * M_PI));
    }
    powerBolt(s, w, h, mark, keyline);
    [NSGraphicsContext restoreGraphicsState];

    [NSGraphicsContext saveGraphicsState];
    [outer addClip];
    [transform concat];
    BOOL warning = on && s.warning;
    // Lift just the mark on hover. The frame, countdown and hit area stay fixed.
    double lift = s.hover * (.89 - .57 * s.lid);
    // The projected width changes continuously through the edge-on pose.
    // Switching sizes on fold.cover would halve the clock in one frame.
    double reference = foldSymbolHeight(s.lid);
    double scale = MIN(1, h / (reference * .79));
    CGContextRef ctx = NSGraphicsContext.currentContext.CGContext;
    CGContextTranslateCTM(ctx, 0, h * .5);
    CGContextScaleCTM(ctx, 1, scale);
    double x = w * .5 + 1.65 * s.mains - (warning ? 1.65 : 0), y = -.31 * s.lid - lift;
    double size = reference - .3 * s.lid;
    // Exchange the two glyphs along one short vertical track. Reversing
    // both the endpoints and the weight retraces each glyph's trajectory.
    double travel = (s.fromState > s.state ? -1 : 1) * size * .82;
    if (s.outgoing > 0) {
        Look prior = s;
        prior.state = s.fromState;
        CGContextSetAlpha(ctx, s.outgoing);
        CGContextBeginTransparencyLayer(ctx, NULL);
        symbol(prior, x, y + travel * (1 - s.outgoing), size,
               active(prior.state) || prior.state == Waiting ? mark : idle, keyline);
        CGContextEndTransparencyLayer(ctx);
        CGContextSetAlpha(ctx, 1 - s.outgoing);
        CGContextBeginTransparencyLayer(ctx, NULL);
    }
    symbol(s, x, y - travel * s.outgoing, size, active(s.state) || s.state == Waiting ? mark : idle, keyline);
    if (s.outgoing > 0) {
        CGContextEndTransparencyLayer(ctx);
    }
    [NSGraphicsContext restoreGraphicsState];
    if (warning) {
        // Anchor the warning to the full silhouette, including the keyboard.
        // Clipping it to the rotating plane would erase it at the hinge.
        CGFloat x = NSMaxX(insideFrame) - 2.8, y = .5 * (NSMinY(body) + fold.front);
        CGFloat height = MAX(6.4, fold.front - NSMinY(body) - .35);
        CGFloat size = MIN(1, height / 8.6);
        fill(box(x - 2.12, y - 4.3 * size, 4.24, 8.6 * size, 1.7), 0xffab54);
        line(x, y - 2.7 * size, x, y + .31 * size, 1.48, 0x281e17);
        dot(x, y + 2.42 * size, .84, 0x281e17);
    }
    finishRim(s, body, mix(idle, ink, strength), paper);
}

static NSImage *RenderFoldArtwork(Look look)
{
    NSSize size = FoldSize(look);
    const CGFloat scale = 2;
    NSBitmapImageRep *bitmap = [[NSBitmapImageRep alloc] initWithBitmapDataPlanes:NULL
                                                                       pixelsWide:size.width * scale
                                                                       pixelsHigh:size.height * scale
                                                                    bitsPerSample:8
                                                                  samplesPerPixel:4
                                                                         hasAlpha:YES
                                                                         isPlanar:NO
                                                                   colorSpaceName:NSDeviceRGBColorSpace
                                                                      bytesPerRow:0
                                                                     bitsPerPixel:0];
    if (!bitmap) {
        return nil;
    }
    NSGraphicsContext *graphics = [NSGraphicsContext graphicsContextWithBitmapImageRep:bitmap];
    if (!graphics) {
        return nil;
    }
    [NSGraphicsContext saveGraphicsState];
    NSGraphicsContext.currentContext = graphics;
    CGContextTranslateCTM(graphics.CGContext, 0, size.height * scale);
    CGContextScaleCTM(graphics.CGContext, scale, -scale);
    DrawFoldArtwork(look);
    [NSGraphicsContext restoreGraphicsState];
    bitmap.size = size;
    NSImage *image = [[NSImage alloc] initWithSize:size];
    [image addRepresentation:bitmap];
    return image;
}
