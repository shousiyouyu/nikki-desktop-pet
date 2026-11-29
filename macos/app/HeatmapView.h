#import <Cocoa/Cocoa.h>
NSImage *KCHeatmapPaletteSwatch(NSInteger palette);

@interface KCHeatmapView : NSView
- (instancetype)initWithFrame:(NSRect)frame counts:(NSDictionary<NSNumber *,NSNumber *> *)counts
                    keyTotal:(NSInteger)keyTotal mouseClicks:(NSInteger)mouseClicks palette:(NSInteger)palette;
@property(nonatomic) NSInteger palette;
- (void)updateCounts:(NSDictionary<NSNumber *,NSNumber *> *)counts keyTotal:(NSInteger)keyTotal mouseClicks:(NSInteger)mouseClicks;
@end
