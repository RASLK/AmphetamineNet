using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AmphetamineNet.Views;

/// <summary>The header edge scrolls with the landscape. The paper, side motifs and
/// bottom edge stay attached to the shell, behind all controls and focus indicators.</summary>
internal sealed class PanelSurround : Control
{
    internal const double EdgeWidth = 13;
    private const double BottomInset = 9;
    private static readonly StreamGeometry SideInsets = StreamGeometry.Parse(
        "M0 0 H13 V560 H0 Z M395 0 H408 V560 H395 Z");

    private sealed record Artwork(IBrush Paper, DrawingGroup Top, DrawingGroup Bottom, DrawingGroup Sides);
    private static readonly Dictionary<string, Artwork> Scenes = new();
    private Artwork? _art;
    private double _depth;
    private bool _winter;
    private bool _gallery;

    public bool HeaderEdge { get; set; }

    internal void SetTheme(string key, bool gallery = false)
    {
        if (!Scenes.TryGetValue(key, out var art))
        {
            Scenes[key] = art = Create(key);
        }
        if (_art != art || _gallery != gallery)
        {
            _art = art;
            _gallery = gallery;
            _winter = key == "newyear";
            InvalidateVisual();
        }
    }

    internal void SetDepth(double? remaining)
    {
        // Only the bottom snowbank changes shape. Keep the rest of the artwork retained.
        var depth = remaining is double ratio ? Math.Round(24 * (1 - Math.Clamp(ratio, 0, 1))) / 24 : .22;
        if (_depth != depth)
        {
            _depth = depth;
            if (_winter && !HeaderEdge)
            {
                InvalidateVisual();
            }
        }
    }

    public override void Render(DrawingContext context)
    {
        if (_art is not { } art)
        {
            return;
        }

        var width = Bounds.Width / 408;
        if (HeaderEdge)
        {
            using var scale = context.PushTransform(Matrix.CreateScale(width, Bounds.Height / 26));
            art.Top.Draw(context);
            return;
        }
        context.DrawRectangle(art.Paper, null, new Rect(Bounds.Size));
        using (context.PushTransform(Matrix.CreateScale(width, Bounds.Height / 560)))
        using (context.PushGeometryClip(SideInsets))
        {
            art.Sides.Draw(context);
        }
        // The footer sits above the shell's lower padding. Keep the trim shallow
        // so its brighter details are confined to the edge of the panel.
        var height = _gallery ? .30 : _winter ? .41 + .15 * _depth : .48;
        using var trim = context.PushClip(new Rect(0, Math.Max(0, Bounds.Height - BottomInset),
            Bounds.Width, Math.Min(Bounds.Height, BottomInset)));
        using var foot = context.PushTransform(Matrix.CreateScale(width, height) *
            Matrix.CreateTranslation(0, Bounds.Height - 64 * height));
        art.Bottom.Draw(context);
    }

    private static Artwork Create(string key)
    {
        var top = new DrawingGroup();
        var bottom = new DrawingGroup();
        var sides = new DrawingGroup();
        using var rim = top.Open();
        using var edge = bottom.Open();
        using var side = sides.Open();
        IBrush paper;
        switch (key)
        {
            case "newyear":
                paper = LitPaper(0xFF274374, 0xFF1B2E59, 0xFF111A36, .76, .25, .78, .65);
                Fill(rim, 0x995778B4, "M0 4 Q29 18 70 15 T144 22 Q218 28 304 18 T408 0 V27 H0 Z");
                Fill(rim, 0xFFDCEDFF, "M0 7 C35 8 41 22 117 20 S200 25 245 22 S315 12 349 14 Q389 16 408 5 V27 H0 Z");
                Fill(rim, Wash(0xFFB1CEEF, 0xFF476DA1, 0xFF172B53), "M0 9 C43 13 39 23 119 22 Q215 30 302 18 C357 12 385 24 408 9 V27 H0 Z");
                Fill(edge, 0x7B4B6CA9, "M0 18 Q24 49 67 49 T141 62 H247 Q277 48 314 49 Q372 53 408 15 V66 H0 Z");
                Fill(edge, 0xFFCBDFF8, "M0 27 Q20 42 39 47 T106 56 Q161 66 242 61 C306 50 326 62 370 44 Q391 39 408 24 V66 H0 Z");
                Fill(edge, Wash(0xFFA1BDE2, 0xFF6789B8, 0xFF3D5A8D), "M0 30 Q31 52 88 56 Q154 69 238 63 C308 53 338 62 377 44 Q393 39 408 28 V66 H0 Z");
                Fill(edge, 0xFFB8D1F2, "M0 44 Q34 60 81 59 L113 65 H0 Z M289 65 Q325 58 365 53 Q395 50 408 37 V65 Z");
                Fill(side, 0x305277BA, "M0 144 C18 169 3 216 8 244 Q14 267 0 307 Z M408 125 Q386 219 408 286 Z M408 397 Q392 472 400 515 L408 538 Z");
                Line(side, 0x648EB7E8, 1.15, "M0 112 C10 156 5 205 2 234 Q-2 268 6 300 Q11 326 4 350 M408 263 Q398 315 404 355 Q410 399 401 441 Q394 491 408 555");
                Sprig(side, 0, 157, .68, true);
                Sprig(side, 408, 214, -.68, true);
                Sprig(edge, 408, 5, -1, true);
                break;
            case "forest":
                paper = LitPaper(0xFF315643, 0xFF203D33, 0xFF142620, .35, .50, .61, .68);
                Fill(rim, 0xB9295542, "M0 1 Q50 27 120 20 Q232 22 336 17 Q383 8 408 2 V26 H0 Z");
                Fill(rim, 0xFF1E3D32, "M0 11 Q88 25 213 22 T408 8 V27 H0 Z");
                Fill(edge, 0x77407554, "M0 17 Q13 42 50 48 T147 66 H0 Z M408 13 Q388 47 341 51 L222 65 H408 Z");
                Fill(edge, 0xFF264D3A, "M0 25 Q36 55 130 63 Q355 66 408 33 V66 H0 Z");
                Fill(side, 0xAB1B382B, "M0 89 Q13 181 6 264 Q4 303 8 359 Q13 437 4 463 L0 548 Z M408 155 Q401 223 406 261 Q409 303 401 350 Q395 446 408 558 Z");
                Line(side, 0x7178B289, 1, "M2 102 Q11 187 4 252 Q1 293 7 342 Q13 416 4 462 L0 547 M405 176 Q400 231 407 280 M406 323 Q398 371 399 422 Q399 499 408 550");
                for (var i = 0; i < 2; i++)
                {
                    Sprig(side, i * 408, 153 + 92 * i, .64 * (1 - i * 2), false);
                    Sprig(side, i * 408, 355 + 52 * i, .64 * (1 - i * 2), false);
                    using var corner = edge.PushTransform(Matrix.CreateScale(1 - 2 * i, 1) * Matrix.CreateTranslation(i * 408, 64));
                    Fill(edge, 0xFF337051, "M0 0 V-49 Q13 -32 9 -14 Q14 -25 28 -31 Q28 -19 13 -9 Q37 -17 51 -13 Q41 -4 23 0 Z");
                    Fill(edge, 0xFF639F68, "M0 0 Q12 -19 23 -19 Q21 -8 12 -5 Q26 -10 32 -7 Q26 0 17 0 Z M25 0 Q42 -11 60 -6 Q51 -1 39 1 Z");
                    Line(edge, 0x789FDE9A, 1, "M4 0 Q10 -9 20 -16 M29 0 L50 -5");
                }
                break;
            case "glass":
                paper = LitPaper(0xFFF9FCFF, 0xFFDBEAFC, 0xFFCEE0F4, .35, .37, .70, .47);
                Fill(side, Wash(0x5D82BBF4, 0x227FC6ED, 0x4C8AB5F1), "M0 143 C14 195 12 249 5 294 S3 400 0 448 Z M408 218 C397 249 396 292 403 342 S405 414 408 444 Z");
                Line(side, 0xA8FFFFFF, .85, "M0 143 C14 195 12 249 5 294 M408 218 C397 249 396 292 403 342 S405 414 408 444");
                Line(side, 0x755B95CF, .95, "M0 99 C13 144 15 207 8 246 M3 302 C-2 343 1 381 8 419 Q14 467 2 548 M408 127 C395 187 407 219 404 246 M403 373 C396 419 407 475 408 552");
                Line(side, 0xCBFFFFFF, 1, "M7 162 Q13 203 7 229 M7 405 Q13 441 8 463 M403 401 Q403 425 407 447");
                Fill(rim, Wash(0x1BFFFFFF, 0x9DEAF9FF, 0xFFCEE4FB), "M0 7 C116 29 310 33 408 0 V28 H0 Z");
                Line(rim, 0x9EFFFFFF, 1.05, "M0 7 C116 29 310 33 408 0");
                Fill(edge, Wash(0x72A7DDFC, 0x93FFFFFF, 0x80A9C9F5), "M-2 43 C78 67 149 58 248 61 S385 47 410 35 V66 H-2 Z");
                Line(edge, 0xA6FFFFFF, 1, "M-2 43 C78 67 149 58 248 61 S385 47 410 35");
                break;
            case "sunset":
                paper = LitPaper(0xFFFFFAEC, 0xFFFCE6D6, 0xFFF4D7DC, .72, .58, .87, .57);
                Fill(rim, 0x698E4A5B, "M0 10 Q74 23 207 18 T408 7 V27 H0 Z");
                Fill(rim, 0xFFF9E3D5, "M0 20 Q64 24 87 23 T204 21 Q343 25 408 16 V27 H0 Z");
                Fill(side, 0x53DD8B8A, "M0 124 L10 178 L3 205 L12 264 L5 310 L10 368 L2 405 L7 435 L0 478 Z M408 171 L398 217 L403 246 L397 291 L404 345 L397 389 L401 446 L396 480 L408 552 Z");
                Line(side, 0x86A55B6E, 1, "M0 124 L10 178 L3 205 L12 264 L5 310 L10 368 L2 405 L7 435 L0 478 M408 171 L398 217 L403 246 L397 291 L404 345 L397 389 L401 446 L396 480 L408 552");
                Line(side, 0xD4FFFAE3, 1.05, "M0 195 l4 12 m-4 84 l4 22 m-6 153 l7 46 l-2 35 M408 197 l-6 28 M408 340 l-5 25 M408 459 l-7 32 l7 27");
                Fill(edge, 0x65F9AF80, "M0 33 Q37 55 126 47 T283 53 Q371 56 408 29 V65 H0 Z");
                Fill(edge, 0x60DE797B, "M0 40 Q81 66 181 54 T337 58 Q388 58 408 39 V65 H0 Z");
                Line(edge, 0xB9FFFFFF, 1.4, "M9 49 H56 M66 52 H148 M255 56 H301 M327 53 H364 M378 43 H396");
                break;
            case "dark":
                paper = LitPaper(0xFF3C3A5D, 0xFF272844, 0xFF18182A, .81, .33, .85, .58);
                Fill(rim, 0xB41A2041, "M0 3 L33 14 L76 10 L139 23 L340 22 L408 6 V27 H0 Z");
                Fill(rim, 0xFF242540, "M0 13 Q60 22 135 23 T408 15 V27 H0 Z");
                Fill(side, 0x5C5C519C, "M0 143 L8 171 L3 222 L12 266 L6 295 L10 329 L2 385 L6 432 L0 493 Z M408 201 L398 252 L407 279 L401 323 L408 349 Z M408 371 L398 432 L405 466 L399 507 L408 553 Z");
                Line(side, 0x83998CCE, .95, "M0 143 L8 171 L3 222 L12 266 L6 295 L10 329 L2 385 L6 432 L0 493 M408 201 L398 252 L407 279 L401 323 L408 349 M408 371 L398 432 L405 466 L399 507 L408 553");
                Fill(edge, 0xFF3C376A, "M0 17 L24 36 L41 33 L65 48 L109 56 L150 62 L280 59 L329 50 L362 45 L393 22 L408 31 V65 H0 Z");
                Fill(edge, 0xFF28284D, "M0 32 L34 48 L52 46 L102 55 L189 63 L315 54 L377 44 L408 31 V65 H0 Z");
                Line(edge, 0x766A61AD, 1, "M0 32 L34 48 L52 46 L102 55 M315 54 L377 44 L408 31");
                break;
            case "aurora":
                paper = LitPaper(0xFF285258, 0xFF263952, 0xFF171B33, .18, .40, .72, .68);
                Fill(rim, 0xA7458690, "M0 5 L26 13 L45 9 L86 19 L117 15 L177 24 L257 20 L306 24 L371 10 L391 14 L408 5 V27 H0 Z");
                Fill(rim, 0xFF263B52, "M0 12 L33 19 L59 16 L101 23 L153 21 L213 26 L307 25 L355 19 L385 20 L408 12 V27 H0 Z");
                Fill(side, 0x5251D6A9, "M0 96 C10 126 16 188 6 241 Q-5 274 0 302 V231 Q11 194 0 174 Z M408 201 Q389 268 401 319 Q407 354 407 388 L415 381 Q413 339 406 319 Q396 259 411 221 Z");
                Line(side, 0x9167DEBC, 1.1, "M0 119 C12 150 13 194 4 228 M0 304 C12 364 10 416 3 464 Q-3 503 4 551 M408 211 Q394 266 402 306 Q410 347 407 379 M407 437 Q399 486 408 550");
                Line(side, 0x71948ECF, 1, "M2 322 Q15 367 9 431 M408 145 Q400 183 406 208 M404 420 Q396 457 401 489");
                Fill(edge, 0xFF22344D, "M0 22 L24 36 L39 29 L65 43 L119 51 L147 62 H262 L306 53 L344 46 L373 29 L389 32 L408 17 V65 H0 Z");
                Fill(edge, 0xFF314D60, "M0 22 L24 36 L39 29 L65 43 L83 46 L56 42 L36 35 L27 40 L0 30 Z M331 50 L373 29 L389 32 L408 17 V24 L390 37 L376 35 Z");
                Line(edge, 0xAB6CC4B0, .9, "M0 22 L24 36 L39 29 L65 43 M346 45 L373 29 L389 32 L408 17");
                break;
            case "ocean":
                paper = LitPaper(0xFFF8FCF6, 0xFFDCF1ED, 0xFFC9E7EB, .60, .29, .72, .79);
                Fill(rim, 0xA3B5ECE6, "M0 5 C56 1 98 23 165 17 S239 22 282 18 S357 9 408 3 V27 H0 Z");
                Fill(rim, 0xFFD2EDEB, "M0 18 C52 12 105 27 173 24 S245 28 287 24 S370 18 408 12 V27 H0 Z");
                Line(rim, 0xD5E4FAF1, 1, "M0 18 C52 12 105 27 173 24 S245 28 287 24 S370 18 408 12");
                Fill(side, 0x574AAEBB, "M0 119 C16 175 6 211 9 267 Q15 301 0 338 Z M408 244 Q389 291 399 355 Q407 399 408 414 Z M0 360 C21 422 5 458 0 501 Z M408 420 Q391 484 408 553 Z");
                Line(side, 0x8770A9B4, 1, "M0 121 C11 152 6 184 9 226 Q12 269 4 286 M0 365 C15 401 10 442 4 468 M408 244 Q396 296 401 333 Q406 365 408 397 M408 420 Q397 474 406 529");
                Line(side, 0xE2FFFFFF, 1.3, "M1 174 C8 194 3 213 6 233 M0 388 C10 415 6 430 4 450 M407 268 Q400 299 404 318 M407 461 Q402 491 408 512");
                Fill(edge, 0x8597D7D6, "M0 24 C50 43 83 48 124 48 Q179 52 208 64 Q241 58 279 51 Q346 43 408 21 V65 H0 Z");
                Fill(edge, 0xC0C9EBE8, "M0 40 C50 62 102 53 146 61 Q248 65 298 55 Q363 56 408 39 V65 H0 Z");
                Line(edge, 0xF5F6FDF8, 1.65, "M0 40 C50 62 102 53 146 61 M282 57 Q363 56 408 39 M11 31 Q42 41 56 42 M367 34 L392 27");
                break;
            case "sakura":
                paper = LitPaper(0xFFFFFAF7, 0xFFFBE8EC, 0xFFF0D0E0, .35, .64, .79, .62);
                Fill(rim, 0xA7F3BCCD, "M0 5 Q42 7 72 17 Q118 22 180 19 Q270 30 328 13 L408 5 V27 H0 Z");
                Fill(rim, 0xFFF7DCE4, "M0 18 Q59 16 93 23 Q187 23 237 26 Q338 25 408 15 V27 H0 Z");
                Line(side, 0x88A4687C, 1.1, "M0 97 Q10 145 6 180 T5 258 Q7 279 1 305 M408 146 Q395 200 402 255 Q410 312 404 353 M408 342 Q395 403 403 452 Q410 508 404 552 M0 370 Q10 407 4 456 Q-1 504 5 540");
                BlossomBranch(side, 0, 170, 1, .45);
                BlossomBranch(side, 408, 263, -1, .40);
                BlossomBranch(side, 1, 420, 1, .38);
                BlossomBranch(side, 407, 487, -1, .41);
                Fill(edge, 0x55E9A5BA, "M0 21 Q48 41 100 44 T158 61 Q225 67 276 47 Q352 46 408 28 V65 H0 Z");
                Fill(edge, 0x80F2C2D0, "M0 37 Q63 54 106 54 Q165 53 203 64 Q259 63 307 57 Q358 50 408 41 V65 H0 Z");
                BlossomBranch(edge, 0, 5, 1);
                BlossomBranch(edge, 408, 18, -1);
                break;
            case "dunes":
                paper = LitPaper(0xFFFFF9E8, 0xFFF9E5CA, 0xFFF0CFAF, .66, .35, .94, .53);
                Fill(rim, 0xC7EAB17D, "M0 4 Q51 22 127 17 Q217 25 287 10 Q337 6 408 3 V27 H0 Z");
                Fill(rim, 0xFFF5DCBF, "M0 13 Q40 19 75 22 Q182 22 235 25 Q335 12 408 12 V27 H0 Z");
                Fill(side, 0x57CC8B5C, "M0 118 Q19 179 2 237 Z M0 230 Q14 265 9 329 Q6 370 0 392 Z M0 394 Q18 443 0 491 Z M408 173 Q391 235 400 294 Q406 320 408 344 Z M408 323 Q390 388 402 459 Q406 490 408 550 Z");
                Line(side, 0x8BBB835F, .9, "M0 137 Q11 170 8 193 M0 243 Q17 294 4 346 M0 416 Q15 458 3 492 M0 483 Q9 511 2 549 M408 193 Q394 247 402 278 M408 353 Q396 401 402 436 M407 441 Q403 475 408 502");
                Line(side, 0xBFFFFCE8, 1.2, "M1 251 Q14 288 8 325 M1 422 Q12 451 6 465 M406 203 Q400 230 401 253 M406 390 Q400 430 407 453");
                Fill(edge, 0x83E6A676, "M0 17 Q54 55 130 47 Q172 45 212 63 Q276 48 322 49 Q372 49 408 28 V65 H0 Z");
                Fill(edge, 0x8FEFBE91, "M0 27 Q40 46 123 61 Q146 65 255 62 Q319 53 348 57 Q367 56 408 42 V65 H0 Z");
                Line(edge, 0xB1FFFFEB, 1.2, "M0 27 Q40 46 123 61 M256 62 Q319 53 348 57 Q367 56 408 42 M13 39 Q44 52 81 56 M351 61 Q377 57 396 49");
                break;
            case "cosmos":
                paper = LitPaper(0xFF442E65, 0xFF30214B, 0xFF191528, .31, .68, .68, .43);
                Fill(rim, 0xAA8C65BD, "M0 9 C53 6 129 27 194 19 Q259 20 304 11 Q368 11 408 2 V27 H0 Z");
                Fill(rim, 0xFF32214E, "M0 16 Q54 15 100 21 Q204 32 287 23 Q372 16 408 11 V27 H0 Z");
                Fill(side, 0x253672DD, "M0 150 Q15 208 8 264 Q5 279 0 329 V278 Q8 238 4 218 Q2 199 0 196 Z M408 274 Q386 329 405 414 Q413 447 408 479 Z");
                Line(side, 0x8DB395EA, .95, "M11 127 L4 200 L8 242 L3 262 M7 292 L10 323 L2 364 M401 281 L398 339 L404 373 L397 396 M3 444 L9 480 L4 520 L0 552 M405 443 L400 493 L408 550");
                Line(side, 0xB4E2C8FF, 1.4, "M4 200 h.2 M8 242 h.2 M10 323 h.2 M2 364 h.2 M398 339 h.2 M397 396 h.2 M9 480 h.2 M400 493 h.2 M404 171 h.2 M398 231 h.2");
                Fill(edge, 0x77673D9D, "M0 22 Q41 24 83 49 Q140 71 197 62 Q262 69 307 49 Q374 42 408 15 V65 H0 Z");
                Line(edge, 0xA7C78FF0, .95, "M0 17 Q54 28 86 47 Q109 54 134 55 M283 55 Q373 42 408 15 M17 33 l22 9 M368 44 l23 -12 M9 49 h.2 M52 54 h.2 M348 55 h.2 M379 50 h.2");
                break;
            case "city":
                paper = LitPaper(0xFF3B4B60, 0xFF2C394B, 0xFF17202D, .83, .67, .81, .61);
                Fill(rim, 0xAD5B7086, "M0 13 V7 H25 V16 H44 V11 H57 V20 H116 V18 H133 V22 H277 V18 H306 V20 H338 V12 H362 V16 H384 V9 H408 V27 H0 Z");
                Fill(rim, 0xFF2F3D51, "M0 15 V12 H18 V21 H66 V19 H87 V25 H312 V19 H359 V22 H391 V15 H408 V27 H0 Z");
                Fill(side, 0x6B5C7893, "M0 113 H7 V213 H11 V249 H0 Z M0 342 H8 V395 H11 V447 H7 V510 H3 V560 H0 Z M408 152 H402 V204 H408 Z M408 249 H401 V303 H397 V352 H408 Z M408 392 H401 V439 H397 V498 H402 V560 H408 Z");
                Line(side, 0x9796ADC4, .9, "M7 135 V213 H11 V249 M8 342 V395 H11 V447 H7 V510 M401 249 V303 H397 V352 M401 392 V439 H397 V498 H402 V560");
                Line(side, 0x9DEACA91, 1.4, "M3 167 h2 m-2 9 h2 m-2 9 h2 m-2 41 h2 M5 368 h2 m-2 39 h3 m-3 10 h3 m-3 30 h2 m-2 10 h2 m-2 10 h2 M403 177 h3 m-3 10 h3 M403 264 h3 m-3 50 h3 m-3 10 h3 m-3 10 h3 M401 454 h3 m-3 15 h3 m-3 10 h3 m-1 45 h3");
                Fill(edge, 0xFF29394C, "M0 19 H16 V34 H32 V28 H47 V43 H73 V50 H97 V61 H280 V55 H303 V49 H331 V40 H352 V35 H369 V42 H391 V25 H407 V18 H408 V66 H0 Z");
                Line(edge, 0xBDFFC47B, 1.1, "M5 38 h3 M5 43 h3 M19 45 h3 M34 37 h2 M41 37 h2 M41 43 h2 M52 48 h4 M361 47 h4 M376 48 h4 M397 31 h3 M397 37 h3 M397 42 h3");
                Line(edge, 0x6B849DB2, 1, "M1 53 H61 M33 58 H85 M335 58 H399 M366 54 H408");
                break;
            case "rain":
                paper = LitPaper(0xFF304F65, 0xFF1B3348, 0xFF101E2D, .25, .50, .58, .76);
                Fill(rim, 0x6D8BB5CC, "M0 10 Q37 18 105 16 T236 19 L408 8 V27 H0 Z");
                Fill(rim, 0xFF1E354B, "M0 13 Q40 23 122 22 T266 21 L408 15 V27 H0 Z");
                Line(rim, 0x91ACDCFA, .8, "M8 16 h20 M41 21 h32 M286 22 h37 M331 19 h45 M384 16 h14");
                Fill(side, 0x424588A9, "M0 94 H11 L5 245 V352 H0 Z M408 140 V470 H397 L401 380 V290 Z");
                Line(side, 0x8278ABCA, 1, "M10 132 L8 192 M5 166 L3 228 M9 224 L6 318 M403 188 L401 264 M407 264 L404 344 M402 320 L399 420 M9 396 L6 464 M5 444 L1 552 M405 426 L402 533");
                Line(side, 0x86C4DCEE, 1.15, "M2 283 L1 307 M4 345 L3 371 M405 366 L404 400 M9 474 L7 524 M408 494 L406 550");
                Fill(edge, 0x78405F77, "M0 33 Q36 52 118 55 L236 59 Q375 52 408 28 V68 H0 Z");
                Line(edge, 0xA88BC9E7, 1, "M-14 40 q22 -6 44 0 q-22 6 -44 0 M22 55 q31 -6 65 0 q-34 6 -65 0 M321 53 q37 -6 59 0 q-22 5 -59 0 M371 40 q27 -7 49 0 q-22 7 -49 0");
                Line(edge, 0xC6FFDF98, 1, "M14 42 h8 M27 47 h12 M362 55 h14 M352 59 h9");
                break;
            case "koi":
                paper = LitPaper(0xFFF6FBEF, 0xFFE0F0E3, 0xFFCCE7DF, .55, .74, .66, .72);
                Fill(rim, 0x7F9CCDBD, "M0 4 Q61 19 125 15 T258 18 Q365 13 408 1 V27 H0 Z");
                Fill(rim, 0xFFD8EEE4, "M0 17 Q58 23 142 21 T299 22 Q371 20 408 9 V27 H0 Z");
                Line(rim, 0xC6F1FFF4, 1.1, "M15 15 Q42 12 78 19 M313 18 Q362 16 386 10");
                Fill(side, 0x8566A691, "M0 160 C16 175 11 197 1 213 C5 198 7 188 0 184 Z M0 303 Q18 323 5 342 L1 322 Z M0 447 C18 460 12 483 0 489 L4 471 Z M408 239 C392 251 395 275 408 285 L405 261 Z M408 385 Q390 401 402 432 L407 413 Z M408 488 Q391 507 408 545 Z");
                Line(side, 0x9A76AA9C, 1, "M0 131 C18 154 12 210 0 230 C12 255 12 294 0 321 M0 363 Q20 407 0 459 Q13 501 0 555 M408 198 C392 229 393 282 408 310 Q394 359 408 386 Q395 431 408 461 M408 465 Q393 504 408 553");
                Line(side, 0xDDFFFFFF, 1.1, "M2 151 Q10 176 7 194 M1 371 Q9 393 8 411 M404 211 Q396 238 399 254 M405 399 Q400 420 407 437 M4 493 Q9 519 2 538");
                Fill(edge, 0x7787C6B3, "M0 21 Q87 78 210 60 Q328 65 408 28 V68 H0 Z");
                for (var i = 0; i < 2; i++)
                {
                    using var pond = edge.PushTransform(Matrix.CreateScale(1 - 2 * i, 1) * Matrix.CreateTranslation(i * 408, 0));
                    Fill(edge, 0xCE4C9581, "M17 49 L1 42 C-15 51 3 66 31 56 C48 49 27 37 8 41 Z");
                    Fill(edge, 0xAA80B993, "M53 59 L72 58 C75 49 38 49 33 57 Q35 66 69 62 Z");
                    Line(edge, 0xF5F0FFF4, 1.2, "M14 58 Q42 59 43 48 M52 50 Q74 47 84 54 M78 57 h13");
                }
                Fill(edge, 0xF9E67E70, "M14 49 Q7 49 5 41 L11 43 Q10 36 14 32 Q19 36 17 42 L23 39 Q23 47 14 49 Z");
                break;
            case "vinyl":
                paper = LitPaper(0xFF583144, 0xFF40243A, 0xFF21131F, .17, .67, .73, .66);
                Fill(rim, 0xFF3B2032, "M0 11 Q128 38 240 19 T408 13 V27 H0 Z");
                Line(rim, 0x84E88579, 1, "M-8 9 Q128 36 240 17 T413 11 M-8 5 Q128 32 240 13 T413 7");
                Fill(side, 0x5D965668, "M0 116 C14 233 16 357 0 546 Z M408 176 C394 283 393 394 408 557 Z");
                Line(side, 0x88965E75, .85, "M0 116 C14 233 16 357 0 546 M0 158 C10 252 13 372 0 511 M0 205 C7 275 9 380 0 478 M408 176 C394 283 393 394 408 557 M408 214 C397 284 398 413 408 529 M408 258 C403 317 401 417 408 497");
                Line(side, 0xA9E3847A, 1, "M3 154 Q9 209 11 249 M11 370 Q9 440 5 478 M404 224 Q398 269 397 311 M399 433 Q402 492 408 533");
                Fill(edge, 0x7B74334D, "M0 6 Q56 18 65 65 H0 Z M408 9 Q352 16 341 65 H408 Z");
                for (var i = 0; i < 4; i++)
                {
                    using var groove = edge.PushTransform(Matrix.CreateTranslation(0, i * 5));
                    Line(edge, 0xA4E3847A, .85, "M0 14 Q44 29 51 66 M408 16 Q363 27 358 65");
                }
                break;
            case "rail":
                paper = LitPaper(0xFF335056, 0xFF1D3841, 0xFF0D212A, .85, .42, .80, .62);
                Fill(rim, 0xC1345965, "M0 12 L31 8 L59 18 L155 22 L220 23 L326 16 L375 18 L408 4 V27 H0 Z");
                Fill(rim, 0xFF1D3842, "M0 11 L68 21 L165 25 L332 19 L408 13 V27 H0 Z");
                Line(rim, 0x7DE8A869, 1, "M0 14 L68 24 L165 27 L332 22 L408 16");
                Fill(side, 0xAA31545C, "M0 108 L10 187 L6 255 L12 333 L6 414 L10 493 L5 560 H0 Z M408 117 L400 193 L404 272 L396 346 L403 417 L396 503 L402 560 H408 Z");
                Line(side, 0x9186A29D, 1, "M0 108 L10 187 L6 255 L12 333 L6 414 L10 493 L5 560 M408 117 L400 193 L404 272 L396 346 L403 417 L396 503 L402 560");
                Line(side, 0x90CB996D, 1.15, "M1 175 h7 M1 188 h7 M1 202 h7 M1 312 h7 M1 326 h9 M1 341 h9 M1 478 h7 M1 493 h7 M401 197 h6 M401 212 h6 M400 330 h7 M399 345 h8 M399 360 h8 M399 489 h8 M398 503 h9 M399 518 h8");
                Fill(edge, 0xB53F656B, "M0 35 L61 49 L124 56 L311 56 L369 45 L408 29 V66 H0 Z");
                Fill(edge, 0xF317393D, "M0 46 L79 60 L320 59 L408 42 V66 H0 Z");
                Line(edge, 0xBED69863, .95, "M0 35 L61 49 L124 56 M302 57 L369 45 L408 29 M0 40 L61 53 L110 58 M332 55 L369 49 L408 34");
                break;
            case "balloon":
                paper = LitPaper(0xFFFFFCF7, 0xFFE5F0FC, 0xFFCCDEF2, .78, .39, .87, .46);
                Fill(rim, 0xA5FFFFFF, "M0 12 Q18 2 38 12 T112 19 Q149 24 179 20 T242 22 Q287 11 316 19 Q366 18 390 4 L408 0 V27 H0 Z");
                Fill(rim, 0xFFD3E8FA, "M0 18 Q50 28 130 23 T291 24 Q323 17 361 20 L408 11 V27 H0 Z");
                Fill(side, 0x7E96BAE0, "M0 130 Q12 136 7 161 Q16 175 8 198 Q13 218 0 230 Z M0 294 Q14 300 7 333 Q13 343 0 369 Z M0 404 Q12 409 6 433 Q15 438 9 463 Q14 486 0 504 Z M408 163 Q398 177 402 198 Q391 224 408 247 Z M408 288 Q397 302 403 331 Q392 349 408 385 Z M408 422 Q395 431 401 461 Q389 481 401 509 Q397 534 408 552 Z");
                Line(side, 0xE7FFFFFF, 1.3, "M0 133 Q11 139 6 163 Q14 177 8 196 M0 296 Q12 302 7 330 Q14 343 3 362 M0 407 Q12 411 6 434 Q15 439 9 460 M408 167 Q399 178 402 200 Q395 220 404 240 M408 290 Q397 302 403 331 Q397 344 402 360 M408 424 Q396 432 401 463 Q392 485 403 506");
                Fill(edge, 0xCEBFDFF8, "M0 24 Q16 21 21 38 Q44 26 55 48 Q74 41 92 56 L285 65 Q305 42 341 49 Q355 22 377 37 Q389 8 408 19 V68 H0 Z");
                Fill(edge, 0xF7FFFFFF, "M0 38 Q13 32 21 46 Q40 39 48 53 Q81 49 109 64 H295 Q310 53 342 55 Q371 40 389 46 Q399 32 408 34 V68 H0 Z");
                break;
            case "ink":
                paper = LitPaper(0xFFFCFAF2, 0xFFF4EFE4, 0xFFE3DEC9, .27, .61, .86, .65);
                Fill(rim, 0xAEACAAA3, "M0 10 L35 17 L104 21 L190 19 L245 22 L305 18 L354 21 L408 10 V27 H0 Z");
                Fill(rim, 0xFFEBE7D9, "M0 14 L51 21 L160 25 L313 23 L374 20 L408 13 V27 H0 Z");
                Line(side, 0x855A6459, 1.4, "M-3 288 L4 235 L7 199 L10 152 M-1 543 L3 488 L1 443 L7 393 L5 352 M410 418 L402 353 L397 317 M408 283 L404 238 L406 185 L401 137 M407 558 L403 512 L406 474 L401 446");
                Fill(side, 0x9846514A, "M6 220 Q13 206 10 190 Z M7 203 Q-1 187 4 174 Z M3 249 Q10 242 11 224 Z M403 363 Q394 343 397 329 Z M401 358 Q411 339 406 331 Z M3 411 Q12 402 11 387 Z M3 444 Q-3 428 0 417 Z M404 492 Q394 476 398 466 Z M404 509 Q411 496 407 483 Z M404 212 Q394 199 397 189 Z");
                Fill(edge, 0x7C848487, "M0 24 L12 31 L29 46 L36 40 L51 47 L57 46 L79 54 L134 60 L307 61 L357 48 L368 40 L376 44 L408 16 V66 H0 Z");
                Fill(edge, 0xC2495053, "M0 38 L14 44 L17 49 L39 52 L66 60 L135 66 H294 L351 58 L379 47 L385 48 L408 29 V66 H0 Z");
                Line(edge, 0xACF1EEE0, .85, "M0 55 L30 57 L55 62 M367 59 L395 48 L408 35");
                break;
            default:
                paper = LitPaper(0xFFFFFAEA, 0xFFF2EFFB, 0xFFDDE0F5, .82, .33, .88, .69);
                Fill(rim, 0x7A9B9BE5, "M0 0 Q56 30 132 18 Q210 14 287 18 T408 5 V27 H0 Z");
                Fill(rim, 0xFFE7EAFE, "M0 11 Q17 1 36 15 Q65 11 86 23 Q161 26 275 23 Q311 15 339 20 Q381 4 408 12 V26 H0 Z");
                Fill(side, 0x669A9CC7, "M0 113 Q13 164 5 229 Q-2 264 0 289 Z M0 351 Q19 412 0 501 Z M408 195 Q391 237 402 306 Q408 347 408 381 Z M408 402 Q392 470 408 554 Z");
                Line(side, 0x8E9C9BC8, 1, "M0 113 Q13 164 5 229 Q-2 264 0 289 M0 351 Q13 390 7 430 Q3 464 0 501 M408 195 Q391 237 402 306 Q408 347 408 381 M408 402 Q397 447 402 495 Q406 524 408 554");
                Line(side, 0xE7FFF8DF, 1.15, "M4 166 Q9 189 5 211 M5 384 Q11 404 7 430 M403 219 Q398 241 400 267 M404 423 Q398 454 402 479");
                Fill(edge, 0xA7CAD2FC, "M0 27 Q26 16 49 41 Q69 33 90 50 Q118 46 147 61 H264 Q291 47 316 52 Q340 34 361 37 Q380 16 408 27 V65 H0 Z");
                Fill(edge, 0xBDFFFFFF, "M0 39 Q18 28 45 45 Q81 43 112 57 Q146 50 173 64 H259 Q309 52 341 54 Q367 33 408 38 V65 H0 Z");
                break;
        }
        return new Artwork(paper, top, bottom, sides);
    }

    // The light is baked into the paper brush. Only the margins carry hard contours.
    private static IBrush LitPaper(uint light, uint midTone, uint shade, double x, double y, double radiusX, double radiusY)
    {
        var source = new RelativePoint(x, y, RelativeUnit.Relative);
        return new RadialGradientBrush
        {
            Center = source,
            GradientOrigin = source,
            RadiusX = new RelativeScalar(radiusX, RelativeUnit.Relative),
            RadiusY = new RelativeScalar(radiusY, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.FromUInt32(light), 0),
                new GradientStop(Color.FromUInt32(midTone), .58),
                new GradientStop(Color.FromUInt32(shade), 1),
            },
        }.ToImmutable();
    }

    private static void BlossomBranch(DrawingContext context, double x, double y, double direction, double scale = 1)
    {
        using var placement = context.PushTransform(Matrix.CreateScale(direction * scale, scale) * Matrix.CreateTranslation(x, y));
        Fill(context, 0x9E9B5E73, "M0 22 Q8 25 14 38 Q15 42 27 47 Q31 49 42 51 Q25 51 18 45 L13 48 L3 55 L9 42 Q6 36 0 33 Z");
        Line(context, 0x8CB47386, 1, "M10 34 L17 28 L18 21 M16 44 L24 40 L29 40 M29 50 L32 53 L37 55");
        Fill(context, 0xC5F3A2BC, "M14 25 q-4 -5 1 -6 q0 -6 4 -3 q4 -4 5 1 q5 4 0 7 q-3 5 -10 1 Z M24 39 q2 -6 5 -4 q5 -2 6 3 q4 3 -2 5 q-7 4 -9 -4 Z M34 54 q0 -6 6 -4 q6 -3 6 2 q3 4 -3 5 q-5 6 -9 -3 Z");
        Fill(context, 0xC0FFDEF1, "M17 20 q0 3 3 3 q3 0 2 -3 q-2 -3 -5 0 Z M29 38 q3 -1 4 2 q-3 3 -4 -2 Z M38 54 q2 -3 5 0 q-2 2 -5 0 Z");
    }

    private static void Sprig(DrawingContext context, double x, double y, double direction, bool frosted)
    {
        using var placement = context.PushTransform(Matrix.CreateScale(direction, 1) * Matrix.CreateTranslation(x, y));
        Line(context, frosted ? 0x8B87A7DAu : 0xAF538C60u, 1.1, "M-1 0 Q8 21 5 38 T2 81");
        for (var i = 0; i < 5; i++)
        {
            using var leaf = context.PushTransform(Matrix.CreateTranslation(3 + 2 * Math.Sin(i * 1.3), i * 14 + 10));
            if (frosted)
            {
                Fill(context, 0x915478AC, "M0 6 L3 -5 L4 1 L9 -6 L7 2 L13 -1 L8 6 L1 9 Z");
                Line(context, 0xA6E2EEFF, .95, "M2 5 L9 -5 M5 7 L13 -1");
            }
            else
            {
                Fill(context, i % 2 == 0 ? 0xA863AF77u : 0xB53F865Cu, "M0 6 Q1 -6 12 -9 Q14 1 0 6 Z M0 6 Q-9 5 -9 -6 Q-2 -3 0 6 Z");
                Line(context, 0x8CB9D999, .8, "M0 6 L8 -4");
            }
        }
    }

    private static IBrush Wash(uint first, uint middle, uint last) => new LinearGradientBrush
    {
        StartPoint = RelativePoint.TopLeft,
        EndPoint = new RelativePoint(.18, 1, RelativeUnit.Relative),
        GradientStops =
        {
            new GradientStop(Color.FromUInt32(first), 0),
            new GradientStop(Color.FromUInt32(middle), .61),
            new GradientStop(Color.FromUInt32(last), 1),
        },
    }.ToImmutable();

    private static void Fill(DrawingContext c, uint color, string path) => Fill(c, new ImmutableSolidColorBrush(color), path);
    private static void Fill(DrawingContext c, IBrush brush, string path) => c.DrawGeometry(brush, null, StreamGeometry.Parse(path));
    private static void Line(DrawingContext c, uint color, double width, string path) =>
        c.DrawGeometry(null, new ImmutablePen(color, width, lineCap: PenLineCap.Round), StreamGeometry.Parse(path));
}
