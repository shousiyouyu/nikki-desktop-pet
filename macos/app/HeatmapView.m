#import "HeatmapView.h"
#import <math.h>

static NSArray<NSArray<NSColor *> *> *KCHeatmapColors(void) {
    static NSArray<NSArray<NSColor *> *> *sets;static dispatch_once_t once;
    dispatch_once(&once,^{
        sets=@[
            @[[NSColor colorWithSRGBRed:.44 green:.71 blue:.65 alpha:1],[NSColor colorWithSRGBRed:.90 green:.91 blue:.84 alpha:1],[NSColor colorWithSRGBRed:.86 green:.30 blue:.24 alpha:1]],
            @[[NSColor colorWithSRGBRed:.57 green:.79 blue:.87 alpha:1],[NSColor colorWithSRGBRed:.84 green:.82 blue:.91 alpha:1],[NSColor colorWithSRGBRed:.61 green:.49 blue:.74 alpha:1]],
            @[[NSColor colorWithSRGBRed:.66 green:.77 blue:.84 alpha:1],[NSColor colorWithSRGBRed:.83 green:.91 blue:.91 alpha:1],[NSColor colorWithSRGBRed:.31 green:.78 blue:.75 alpha:1]],
            @[[NSColor colorWithSRGBRed:.66 green:.81 blue:.91 alpha:1],[NSColor colorWithSRGBRed:.94 green:.83 blue:.88 alpha:1],[NSColor colorWithSRGBRed:.83 green:.30 blue:.52 alpha:1]]
        ];
    });return sets;
}
NSImage *KCHeatmapPaletteSwatch(NSInteger palette) {
    NSArray<NSColor *> *set=KCHeatmapColors()[MAX(0,MIN(3,palette))];NSImage *image=[[NSImage alloc] initWithSize:NSMakeSize(60,14)];
    [image lockFocus];NSBezierPath *shape=[NSBezierPath bezierPathWithRoundedRect:NSMakeRect(0,0,60,14) xRadius:4 yRadius:4];
    NSGradient *gradient=[[NSGradient alloc] initWithColors:@[set[0],set[1],set[2]]];[gradient drawInBezierPath:shape angle:0];
    [image unlockFocus];return image;
}

@implementation KCHeatmapView {
    NSDictionary<NSNumber *,NSNumber *> *_counts;
    NSInteger _keyTotal, _mouseClicks;
}
- (instancetype)initWithFrame:(NSRect)frame counts:(NSDictionary<NSNumber *,NSNumber *> *)counts
                    keyTotal:(NSInteger)keyTotal mouseClicks:(NSInteger)mouseClicks palette:(NSInteger)palette {
    self=[super initWithFrame:frame];if(!self)return nil;_counts=[counts copy];_keyTotal=keyTotal;_mouseClicks=mouseClicks;_palette=MAX(0,MIN(3,palette));return self;
}
- (void)updateCounts:(NSDictionary<NSNumber *,NSNumber *> *)counts keyTotal:(NSInteger)keyTotal mouseClicks:(NSInteger)mouseClicks {
    _counts=[counts copy];_keyTotal=keyTotal;_mouseClicks=mouseClicks;self.needsDisplay=YES;
}
- (BOOL)isFlipped { return YES; }
- (NSColor *)heatColor:(double)value active:(BOOL)active {
    NSArray<NSColor *> *set=KCHeatmapColors()[MAX(0,MIN(3,_palette))];double p=MAX(0,MIN(1,value));NSColor *a,*b;double t;
    if(p<.5){a=set[0];b=set[1];t=p*2;}else{a=set[1];b=set[2];t=(p-.5)*2;}
    NSColor *x=[a colorUsingColorSpace:NSColorSpace.sRGBColorSpace],*y=[b colorUsingColorSpace:NSColorSpace.sRGBColorSpace];
    return [NSColor colorWithSRGBRed:x.redComponent+(y.redComponent-x.redComponent)*t green:x.greenComponent+(y.greenComponent-x.greenComponent)*t blue:x.blueComponent+(y.blueComponent-x.blueComponent)*t alpha:active?.94:.32];
}
- (void)drawRow:(NSArray<NSString *> *)labels codes:(NSArray<NSNumber *> *)codes x:(CGFloat)x y:(CGFloat)y gap:(CGFloat)gap max:(NSInteger)maximum {
    for(NSUInteger i=0;i<labels.count;i++){
        NSInteger count=[_counts[codes[i]] integerValue];double heat=maximum>0&&count>0?log(count+1)/log(maximum+1):0;
        NSPoint center=NSMakePoint(x+i*gap+gap*.5,y+20);NSRect circle=NSMakeRect(center.x-14.5,center.y-14.5,29,29);
        [[self heatColor:.08+heat*.92 active:count>0] setFill];[[NSBezierPath bezierPathWithOvalInRect:circle] fill];
        [[NSColor colorWithWhite:1 alpha:.30] setStroke];NSBezierPath *ring=[NSBezierPath bezierPathWithOvalInRect:circle];ring.lineWidth=.8;[ring stroke];
        NSFont *font=[NSFont boldSystemFontOfSize:labels[i].length>3?8.5:11];NSShadow *shadow=[NSShadow new];shadow.shadowColor=[NSColor colorWithWhite:0 alpha:.38];shadow.shadowBlurRadius=2;shadow.shadowOffset=NSMakeSize(0,-1);
        NSDictionary *attrs=@{NSFontAttributeName:font,NSForegroundColorAttributeName:NSColor.whiteColor,NSShadowAttributeName:shadow};
        NSSize size=[labels[i] sizeWithAttributes:attrs];[labels[i] drawAtPoint:NSMakePoint(center.x-size.width/2,center.y-size.height/2) withAttributes:attrs];
    }
}
- (void)drawRect:(NSRect)dirty {
    NSShadow *textShadow=[NSShadow new];textShadow.shadowColor=[NSColor colorWithWhite:0 alpha:.42];textShadow.shadowBlurRadius=3;textShadow.shadowOffset=NSMakeSize(0,-1);
    NSDictionary *heading=@{NSFontAttributeName:[NSFont systemFontOfSize:22 weight:NSFontWeightSemibold],NSForegroundColorAttributeName:NSColor.whiteColor,NSShadowAttributeName:textShadow};
    [@"今日输入热力图" drawAtPoint:NSMakePoint(32,18) withAttributes:heading];
    NSArray *names=@[@"薄荷珊瑚",@"蓝紫雾",@"冰川青",@"蓝粉莓"];
    NSDateFormatter *date=[NSDateFormatter new];date.dateFormat=@"yyyy-MM-dd";
    [[NSString stringWithFormat:@"%@  ·  %@",[date stringFromDate:NSDate.date], names[MAX(0,MIN(3,_palette))]] drawAtPoint:NSMakePoint(34,49) withAttributes:@{NSFontAttributeName:[NSFont systemFontOfSize:13 weight:NSFontWeightMedium],NSForegroundColorAttributeName:[NSColor colorWithWhite:1 alpha:.94],NSShadowAttributeName:textShadow}];
    NSInteger maximum=0;for(NSNumber *n in _counts.allValues)maximum=MAX(maximum,n.integerValue);
    [self drawRow:@[@"Esc"] codes:@[@27] x:45 y:112 gap:28 max:maximum];
    [self drawRow:@[@"F1",@"F2",@"F3",@"F4",@"F5",@"F6",@"F7",@"F8",@"F9",@"F10",@"F11",@"F12"] codes:@[@112,@113,@114,@115,@116,@117,@118,@119,@120,@121,@122,@123] x:180 y:112 gap:30 max:maximum];
    [self drawRow:@[@"`",@"1",@"2",@"3",@"4",@"5",@"6",@"7",@"8",@"9",@"0",@"-",@"=",@"⌫"] codes:@[@192,@49,@50,@51,@52,@53,@54,@55,@56,@57,@48,@189,@187,@8] x:38 y:166 gap:31 max:maximum];
    [self drawRow:@[@"Tab",@"Q",@"W",@"E",@"R",@"T",@"Y",@"U",@"I",@"O",@"P",@"[",@"]",@"\\"] codes:@[@9,@81,@87,@69,@82,@84,@89,@85,@73,@79,@80,@219,@221,@220] x:38 y:222 gap:31 max:maximum];
    [self drawRow:@[@"Caps",@"A",@"S",@"D",@"F",@"G",@"H",@"J",@"K",@"L",@";",@"'",@"↵"] codes:@[@20,@65,@83,@68,@70,@71,@72,@74,@75,@76,@186,@222,@13] x:58 y:278 gap:31 max:maximum];
    [self drawRow:@[@"Shift",@"Z",@"X",@"C",@"V",@"B",@"N",@"M",@",",@".",@"/",@"Shift"] codes:@[@160,@90,@88,@67,@86,@66,@78,@77,@188,@190,@191,@161] x:88 y:334 gap:31 max:maximum];
    [self drawRow:@[@"Ctrl",@"Win",@"Alt",@"Space",@"Alt",@"Win",@"Menu",@"Ctrl"] codes:@[@162,@91,@164,@32,@165,@92,@93,@163] x:145 y:390 gap:31 max:maximum];
    [self drawRow:@[@"Prt",@"Scr",@"Pause"] codes:@[@44,@145,@19] x:586 y:166 gap:31 max:maximum];
    [self drawRow:@[@"Ins",@"Home",@"PgUp"] codes:@[@45,@36,@33] x:586 y:222 gap:31 max:maximum];
    [self drawRow:@[@"Del",@"End",@"PgDn"] codes:@[@46,@35,@34] x:586 y:278 gap:31 max:maximum];
    [self drawRow:@[@"←",@"↑",@"→"] codes:@[@37,@38,@39] x:586 y:334 gap:31 max:maximum];
    [self drawRow:@[@"↓"] codes:@[@40] x:617 y:390 gap:31 max:maximum];
    [self drawRow:@[@"Num",@"/",@"×",@"−"] codes:@[@144,@111,@106,@109] x:714 y:166 gap:31 max:maximum];
    [self drawRow:@[@"7",@"8",@"9",@"+"] codes:@[@103,@104,@105,@107] x:714 y:222 gap:31 max:maximum];
    [self drawRow:@[@"4",@"5",@"6"] codes:@[@100,@101,@102] x:714 y:278 gap:31 max:maximum];
    [self drawRow:@[@"1",@"2",@"3",@"↵"] codes:@[@97,@98,@99,@13] x:714 y:334 gap:31 max:maximum];
    [self drawRow:@[@"0",@"."] codes:@[@96,@110] x:714 y:390 gap:31 max:maximum];
    NSString *summary=[NSString stringWithFormat:@"当日总输入次数  %ld   按键 %ld  ·  鼠标 %ld",(long)(_keyTotal+_mouseClicks),(long)_keyTotal,(long)_mouseClicks];
    [summary drawAtPoint:NSMakePoint(34,445) withAttributes:@{NSFontAttributeName:[NSFont systemFontOfSize:18 weight:NSFontWeightSemibold],NSForegroundColorAttributeName:NSColor.whiteColor,NSShadowAttributeName:textShadow}];
    [@"右上角 × 关闭" drawAtPoint:NSMakePoint(842,454) withAttributes:@{NSFontAttributeName:[NSFont systemFontOfSize:12 weight:NSFontWeightMedium],NSForegroundColorAttributeName:NSColor.whiteColor,NSShadowAttributeName:textShadow}];
}
@end
