#import <Cocoa/Cocoa.h>
#import <ApplicationServices/ApplicationServices.h>
#import "PetView.h"
#import "MacKeys.h"
#import "HeatmapView.h"
#import "ChatAPI.h"
#import <math.h>
#include <stdlib.h>

static NSMutableDictionary<NSNumber *, NSNumber *> *KCKeyCounts;
static NSInteger KCTotalKeys, KCMouseClicks;
static NSString *KCStatsDirectory, *KCStatsPath(NSDate *date);
static NSDate *KCDay;
static BOOL KCStatsDirty;
static void KCRollover(void);
static NSString *KCStatsPath(NSDate *date) {
    NSDateFormatter *formatter=[NSDateFormatter new];formatter.locale=[[NSLocale alloc] initWithLocaleIdentifier:@"en_US_POSIX"];
    formatter.timeZone=NSTimeZone.localTimeZone;formatter.dateFormat=@"yyyy-MM-dd";
    return [KCStatsDirectory stringByAppendingPathComponent:[[formatter stringFromDate:date] stringByAppendingString:@".csv"]];
}
static void KCLoadStats(void) {
    KCStatsDirectory=[[[NSFileManager defaultManager] URLsForDirectory:NSApplicationSupportDirectory inDomains:NSUserDomainMask].firstObject.path
                         stringByAppendingPathComponent:@"KeycatDesktop/Statistics"];
    KCDay=[NSCalendar.currentCalendar startOfDayForDate:NSDate.date];KCKeyCounts=[NSMutableDictionary dictionary];KCTotalKeys=KCMouseClicks=0;
    NSArray *rows=[[[NSString alloc] initWithContentsOfFile:KCStatsPath(NSDate.date) encoding:NSUTF8StringEncoding error:nil] componentsSeparatedByCharactersInSet:NSCharacterSet.newlineCharacterSet];
    for(NSUInteger i=1;i<rows.count;i++){
        NSArray *parts=[rows[i] componentsSeparatedByString:@","];if(parts.count<3)continue;NSInteger count=[parts[2] integerValue];
        if([parts[0] isEqualToString:@"key"]&&parts.count>3)KCKeyCounts[@([parts[1] integerValue])]=@(count);
        else if([parts[0] isEqualToString:@"total"])KCTotalKeys=count;else if([parts[0] isEqualToString:@"mouse"])KCMouseClicks=count;
    }
}
static void KCSaveStats(void) {
    if(!KCStatsDirty)return;
    [[NSFileManager defaultManager] createDirectoryAtPath:KCStatsDirectory withIntermediateDirectories:YES attributes:nil error:nil];
    NSMutableString *csv=[NSMutableString stringWithString:@"type,code,count,label\n"];
    [csv appendFormat:@"total,,%ld,\nmouse,,%ld,\n",(long)KCTotalKeys,(long)KCMouseClicks];
    NSArray *codes=[KCKeyCounts.allKeys sortedArrayUsingSelector:@selector(compare:)];
    for(NSNumber *code in codes){NSString *label=KCKeyLabel(code.integerValue)?:@"";label=[[label stringByReplacingOccurrencesOfString:@"\"" withString:@"\"\""] stringByReplacingOccurrencesOfString:@"\n" withString:@" "];[csv appendFormat:@"key,%@,%@,\"%@\"\n",code,KCKeyCounts[code],label];}
    [csv writeToFile:KCStatsPath(KCDay) atomically:YES encoding:NSUTF8StringEncoding error:nil];KCStatsDirty=NO;
}
static void KCRollover(void) {
    NSDate *today=[NSCalendar.currentCalendar startOfDayForDate:NSDate.date];
    if([today isEqualToDate:KCDay])return;
    KCSaveStats();KCDay=today;KCKeyCounts=[NSMutableDictionary dictionary];KCTotalKeys=KCMouseClicks=0;
}
static void KCRecordKey(NSInteger key) {
    KCRollover();
    NSNumber *code=@(key);KCKeyCounts[code]=@([KCKeyCounts[code] integerValue]+1);KCTotalKeys++;KCStatsDirty=YES;
}
static void KCRecordClick(void) { KCRollover();KCMouseClicks++;KCStatsDirty=YES; }
static NSString *KCTodayReport(void) {
    NSDateFormatter *formatter=[NSDateFormatter new];formatter.dateFormat=@"yyyy-MM-dd";
    NSMutableString *report=[NSMutableString stringWithFormat:@"日期：%@\n总按键次数：%ld\n鼠标点击次数：%ld\n\n各键次数：\n",[formatter stringFromDate:KCDay],(long)KCTotalKeys,(long)KCMouseClicks];
    NSArray *codes=[KCKeyCounts.allKeys sortedArrayUsingComparator:^NSComparisonResult(NSNumber *a,NSNumber *b){NSInteger x=KCKeyCounts[a].integerValue,y=KCKeyCounts[b].integerValue;return x==y?[a compare:b]:(x>y?NSOrderedAscending:NSOrderedDescending);}];
    for(NSNumber *code in codes)[report appendFormat:@"%@：%@\n",KCKeyLabel(code.integerValue)?:[NSString stringWithFormat:@"Key %ld",(long)code.integerValue],KCKeyCounts[code]];
    [report appendFormat:@"\n每日 CSV 文件夹：%@",KCStatsDirectory];return report;
}

@interface KCPetPanel : NSPanel
@end
@implementation KCPetPanel
- (BOOL)canBecomeKeyWindow { return NO; }
- (BOOL)canBecomeMainWindow { return NO; }
@end

@interface KCController : NSObject <NSApplicationDelegate,NSMenuDelegate,NSWindowDelegate>
- (void)receiveType:(CGEventType)type event:(CGEventRef)event;
- (void)reenableTap;
- (void)toggleHeatmap:(id)sender;
- (void)closeHeatmap:(id)sender;
@end

@interface KCHeatmapPanel : NSPanel
@end
@implementation KCHeatmapPanel
- (BOOL)canBecomeKeyWindow { return NO; }
- (BOOL)canBecomeMainWindow { return NO; }
@end

static CGEventRef Monitor(CGEventTapProxy proxy, CGEventType type, CGEventRef event, void *context) {
    KCController *controller=(__bridge KCController *)context;
    if(type==kCGEventTapDisabledByTimeout || type==kCGEventTapDisabledByUserInput)
        [controller reenableTap];
    else if(event) [controller receiveType:type event:event];
    return event;
}
static double Now(void) { return NSProcessInfo.processInfo.systemUptime; }
static NSInteger StyleDefault(NSString *key, NSInteger fallback) {
    NSInteger value=[NSUserDefaults.standardUserDefaults integerForKey:key];
    return value>=0&&value<=3?value:fallback;
}
static double ScaleRatio(id storedRatio) {
    if (![storedRatio isKindOfClass:NSNumber.class]) return 1;
    double ratio=[storedRatio doubleValue];
    return isfinite(ratio) ? fmax(.01, fmin(2.0, ratio)) : 1;
}
static NSSize PetSize(double ratio) {
    return NSMakeSize(306 * ratio, 298 * ratio);
}

@implementation KCController {
    KCPetPanel *_window;
    KCHeatmapPanel *_heatmapPanel;
    NSWindow *_chatWindow;
    KCPetView *_pet;
    NSButton *_statsButton, *_chatButton, *_chatSendButton;
    NSTextView *_chatTranscript;
    NSTextField *_chatInput, *_chatStatus, *_chatModelLabel;
    NSMutableArray<NSDictionary<NSString *,NSString *> *> *_chatHistory;
    NSRange _chatPendingRange;
    NSString *_chatModel;
    NSInteger _heatmapPalette;
    NSStatusItem *_status;
    NSMenu *_menu;
    NSSlider *_sizeSlider;
    NSTextField *_sizeValue;
    NSTimer *_timer;
    CFMachPortRef _tap;
    CFRunLoopSourceRef _source;
    double _lastConsentCheck, _scale;
    NSPoint _resizeAnchor;
    BOOL _alwaysOnTop, _through, _menuOpen, _permission;
}
- (void)applicationDidFinishLaunching:(NSNotification *)notification {
    NSUserDefaults *defaults=NSUserDefaults.standardUserDefaults;
    [defaults registerDefaults:@{@"cat":@3,@"keyboard":@1,@"mouse":@3,@"labels":@YES,@"alwaysOnTop":@YES,
                                 @"mouseThrough":@NO,@"size":@1.0,@"heatmapPalette":@0,@"chatModel":@"gpt-6.2-astra"}];
    KCLoadStats();
    _heatmapPalette=MAX(0,MIN(3,[defaults integerForKey:@"heatmapPalette"]));
    _chatModel=[defaults stringForKey:@"chatModel"]?:@"gpt-6.2-astra";_chatHistory=[NSMutableArray array];
    _scale=ScaleRatio([defaults objectForKey:@"size"]);
    _through=[defaults boolForKey:@"mouseThrough"];_alwaysOnTop=[defaults boolForKey:@"alwaysOnTop"];
    NSRect frame=(NSRect){NSZeroPoint,PetSize(_scale)};
    _window=[[KCPetPanel alloc] initWithContentRect:frame styleMask:NSWindowStyleMaskBorderless|NSWindowStyleMaskNonactivatingPanel
                                    backing:NSBackingStoreBuffered defer:NO];
    _window.minSize=NSMakeSize(1,1);
    [_window setFrame:frame display:NO];
    _window.title=@"键盘小黑猫";_window.opaque=NO;_window.backgroundColor=NSColor.clearColor;
    _window.hasShadow=NO;_window.hidesOnDeactivate=NO;_window.releasedWhenClosed=NO;
    _window.level=_alwaysOnTop?NSFloatingWindowLevel:NSNormalWindowLevel;
    _window.collectionBehavior=NSWindowCollectionBehaviorCanJoinAllSpaces|NSWindowCollectionBehaviorFullScreenAuxiliary|
                               NSWindowCollectionBehaviorIgnoresCycle;
    _window.ignoresMouseEvents=_through;
    _pet=[[KCPetView alloc] initWithFrame:frame];_pet.catStyle=StyleDefault(@"cat",3);_pet.keyboardStyle=StyleDefault(@"keyboard",1);
    _pet.mouseStyle=StyleDefault(@"mouse",3);_pet.showsLabels=[defaults boolForKey:@"labels"];
    _statsButton=[NSButton buttonWithTitle:@"输入统计" target:self action:@selector(toggleHeatmap:)];
    _statsButton.frame=NSMakeRect(8*_scale,213*_scale,78*_scale,25*_scale);_statsButton.bordered=NO;_statsButton.wantsLayer=YES;
    _statsButton.layer.cornerRadius=8;_statsButton.layer.backgroundColor=[NSColor colorWithSRGBRed:.18 green:.48 blue:.46 alpha:.9].CGColor;
    _statsButton.attributedTitle=[[NSAttributedString alloc] initWithString:@"输入统计" attributes:@{NSFontAttributeName:[NSFont systemFontOfSize:11 weight:NSFontWeightSemibold],NSForegroundColorAttributeName:NSColor.whiteColor}];
    _statsButton.toolTip=@"查看当日键盘输入热力图";[_pet addSubview:_statsButton];
    _chatButton=[NSButton buttonWithTitle:@"GPT 聊聊" target:self action:@selector(openChat:)];
    _chatButton.frame=NSMakeRect(8*_scale,180*_scale,78*_scale,25*_scale);_chatButton.bordered=NO;_chatButton.wantsLayer=YES;
    _chatButton.layer.cornerRadius=8;_chatButton.layer.backgroundColor=[NSColor colorWithSRGBRed:.27 green:.39 blue:.59 alpha:.92].CGColor;
    _chatButton.attributedTitle=[[NSAttributedString alloc] initWithString:@"GPT 聊聊" attributes:@{NSFontAttributeName:[NSFont systemFontOfSize:11 weight:NSFontWeightSemibold],NSForegroundColorAttributeName:NSColor.whiteColor}];
    _chatButton.toolTip=@"和 GPT 对话";[_pet addSubview:_chatButton];
    _pet.autoresizingMask=NSViewWidthSizable|NSViewHeightSizable;_window.contentView=_pet;
    _status=[NSStatusBar.systemStatusBar statusItemWithLength:NSSquareStatusItemLength];
    NSImage *icon=[NSImage imageWithSystemSymbolName:@"pawprint.fill" accessibilityDescription:@"键盘小黑猫"];
    if(icon){icon.template=YES;_status.button.image=icon;} else _status.button.title=@"猫";
    _status.button.toolTip=@"键盘小黑猫 · 设置";
    _menu=[[NSMenu alloc] initWithTitle:@"键盘小黑猫"];_menu.autoenablesItems=NO;_menu.delegate=self;
    _status.menu=_menu;_pet.menu=_menu;
    NSString *origin=[defaults stringForKey:@"origin"];BOOL restored=NO;
    if(origin){NSPoint p=NSPointFromString(origin);if(isfinite(p.x)&&isfinite(p.y)){[_window setFrameOrigin:p];restored=[self windowOnScreen];}}
    if(!restored)[self dockToCorner];
    _window.delegate=self;[_window orderFrontRegardless];
    [[NSNotificationCenter defaultCenter] addObserver:self selector:@selector(displayChanged:) name:NSApplicationDidChangeScreenParametersNotification object:nil];
    [self refreshTap];[self rebuildMenu];
    _timer=[NSTimer timerWithTimeInterval:1./40. target:self selector:@selector(tick:) userInfo:nil repeats:YES];
    _timer.tolerance=.004;[[NSRunLoop mainRunLoop] addTimer:_timer forMode:NSRunLoopCommonModes];
    if(!_pet.hasArt){
        NSAlert *alert=[NSAlert new];alert.messageText=@"桌宠图像资源缺失";
        alert.informativeText=@"请从安装包重新安装完整的“键盘小黑猫”应用。";[alert runModal];[NSApp terminate:nil];return;
    }
    if(!_permission && ![defaults boolForKey:@"explainedInput"]){
        [defaults setBool:YES forKey:@"explainedInput"];
        dispatch_async(dispatch_get_main_queue(),^{
            NSAlert *alert=[NSAlert new];alert.messageText=@"让小猫跟着你打字";
            alert.informativeText=@"允许“输入监控”后，小猫能在你使用其他应用时敲键盘。桌宠只使用物理按键编号驱动动画，按键名称短暂显示在本机。你可以随时在菜单栏的猫爪中关闭键帽显示。";
            [alert addButtonWithTitle:@"前往授权"];[alert addButtonWithTitle:@"稍后"];
            if([alert runModal]==NSAlertFirstButtonReturn)[self permissionAction:nil];
        });
    }
}
- (BOOL)windowOnScreen {
    for(NSScreen *s in NSScreen.screens)if(NSIntersectsRect(_window.frame,s.visibleFrame))return YES;
    return NO;
}
- (void)dockToCorner {
    NSScreen *screen=_window.screen?:NSScreen.mainScreen?:NSScreen.screens.firstObject;
    if(!screen)return;NSRect area=screen.visibleFrame;
    [_window setFrameOrigin:NSMakePoint(NSMaxX(area)-_window.frame.size.width-16,NSMinY(area)+12)];
}
- (void)saveOrigin {
    if(!_window || ![self windowOnScreen])return;
    [NSUserDefaults.standardUserDefaults setObject:NSStringFromPoint(_window.frame.origin) forKey:@"origin"];
}
- (void)windowDidMove:(NSNotification *)n {
    [NSObject cancelPreviousPerformRequestsWithTarget:self selector:@selector(saveOrigin) object:nil];
    [self performSelector:@selector(saveOrigin) withObject:nil afterDelay:.25];
}
- (void)displayChanged:(NSNotification *)n {
    if(![self windowOnScreen]){[self dockToCorner];[self saveOrigin];}
}
- (void)disconnectTap {
    if(_source){CFRunLoopRemoveSource(CFRunLoopGetMain(),_source,kCFRunLoopCommonModes);CFRelease(_source);_source=NULL;}
    if(_tap){CFMachPortInvalidate(_tap);CFRelease(_tap);_tap=NULL;}
}
- (void)reenableTap { if(_tap&&_permission&&_window.visible)CGEventTapEnable(_tap,true); }
- (void)refreshTap {
    _lastConsentCheck=Now();_permission=CGPreflightListenEventAccess();
    if(!_permission||!_window.visible){[self disconnectTap];return;}
    if(_tap&&CFMachPortIsValid(_tap)){if(!CGEventTapIsEnabled(_tap))[self reenableTap];return;}
    [self disconnectTap];
    CGEventMask mask=CGEventMaskBit(kCGEventKeyDown)|CGEventMaskBit(kCGEventFlagsChanged)|
        CGEventMaskBit(kCGEventLeftMouseDown)|CGEventMaskBit(kCGEventLeftMouseUp)|CGEventMaskBit(kCGEventRightMouseDown)|CGEventMaskBit(kCGEventRightMouseUp)|
        CGEventMaskBit(kCGEventOtherMouseDown)|CGEventMaskBit(kCGEventOtherMouseUp);
    _tap=CGEventTapCreate(kCGSessionEventTap,kCGHeadInsertEventTap,kCGEventTapOptionListenOnly,mask,Monitor,(__bridge void *)self);
    if(!_tap)return;
    _source=CFMachPortCreateRunLoopSource(kCFAllocatorDefault,_tap,0);
    if(!_source){[self disconnectTap];return;}
    CFRunLoopAddSource(CFRunLoopGetMain(),_source,kCFRunLoopCommonModes);CGEventTapEnable(_tap,true);
}
- (void)receiveType:(CGEventType)type event:(CGEventRef)event {
    if(!_window.visible||_menuOpen||NSApp.modalWindow)return;
    double t=Now();
    if(type==kCGEventKeyDown||type==kCGEventFlagsChanged){
        CGKeyCode code=(CGKeyCode)CGEventGetIntegerValueField(event,kCGKeyboardEventKeycode);
        if(type==kCGEventFlagsChanged && code!=57 && !CGEventSourceKeyState(kCGEventSourceStateCombinedSessionState,code))return;
        NSInteger vk=KCArtworkKey(code);KCRecordKey(vk?vk:512+code);[_pet strike:vk label:KCKeyLabel(vk) at:t];return;
    }
    if(type==kCGEventLeftMouseDown||type==kCGEventRightMouseDown||type==kCGEventLeftMouseUp||type==kCGEventRightMouseUp||type==kCGEventOtherMouseDown||type==kCGEventOtherMouseUp){
        NSInteger side=CGEventGetIntegerValueField(event,kCGMouseEventButtonNumber);
        if(type==kCGEventLeftMouseDown||type==kCGEventRightMouseDown||type==kCGEventOtherMouseDown)KCRecordClick();
        [_pet button:side down:(type==kCGEventLeftMouseDown||type==kCGEventRightMouseDown) at:t];
    }
}
- (void)tick:(NSTimer *)timer {
    if(!_window.visible)return;double t=Now();
    if(t-_lastConsentCheck>3)[self refreshTap];
    if(t-_lastStatsSave>5){KCRollover();KCSaveStats();_lastStatsSave=t;if(_heatmapPanel.isVisible)[((KCHeatmapView *)_heatmapPanel.contentView) updateCounts:KCKeyCounts keyTotal:KCTotalKeys mouseClicks:KCMouseClicks];}
    NSPoint p=NSEvent.mouseLocation;
    NSPoint windowPoint=[_window convertPointFromScreen:p];NSPoint local=[_pet convertPoint:windowPoint fromView:nil];
    local=NSMakePoint(75+306*local.x/_pet.bounds.size.width,9+298*local.y/_pet.bounds.size.height);
    NSScreen *display=_window.screen?:NSScreen.mainScreen;
    for(NSScreen *s in NSScreen.screens)if(NSPointInRect(p,s.frame)){display=s;break;}
    NSRect f=display.frame;NSPoint norm=NSZeroPoint;
    if(f.size.width>0&&f.size.height>0)norm=NSMakePoint(2*(p.x-NSMinX(f))/f.size.width-1,1-2*(p.y-NSMinY(f))/f.size.height);
    NSUInteger buttons=NSEvent.pressedMouseButtons;
    if(!_menuOpen&&!NSApp.modalWindow)[_pet samplePointer:local onScreen:norm left:(buttons&1)!=0 right:(buttons&2)!=0 at:t];
    [_pet advance:t];
}
- (void)permissionAction:(id)sender {
    if(!CGPreflightListenEventAccess())CGRequestListenEventAccess();
    [self refreshTap];
    if(!_permission){
        NSURL *url=[NSURL URLWithString:@"x-apple.systempreferences:com.apple.preference.security?Privacy_ListenEvent"];
        [[NSWorkspace sharedWorkspace] openURL:url];
    }else if(!_tap&&_window.visible){
        NSAlert *alert=[NSAlert new];alert.messageText=@"请重新打开键盘小黑猫";
        alert.informativeText=@"若系统已允许输入监控，请退出并重开应用，让授权生效。";[alert runModal];
    }
}
- (NSMenuItem *)entry:(NSString *)title action:(SEL)action menu:(NSMenu *)menu {
    NSMenuItem *item=[[NSMenuItem alloc] initWithTitle:title action:action keyEquivalent:@""];
    item.target=self;[menu addItem:item];return item;
}
- (void)styleGroup:(NSString *)title choices:(NSArray<NSString *> *)choices current:(NSInteger)current
             action:(SEL)action resource:(NSString *)format {
    NSMenu *sub=[[NSMenu alloc] initWithTitle:title];
    NSMenuItem *group=[self entry:title action:NULL menu:_menu];group.submenu=sub;
    [choices enumerateObjectsUsingBlock:^(NSString *name,NSUInteger i,BOOL *stop){
        NSMenuItem *item=[self entry:name action:action menu:sub];item.tag=(NSInteger)i;
        item.state=current==(NSInteger)i?NSControlStateValueOn:NSControlStateValueOff;
        NSString *key=[NSString stringWithFormat:format,(long)i];
        item.image=[self->_pet thumbnail:key maxWidth:action==@selector(keyboardAction:)?75:30];
    }];
}
- (void)rebuildMenu {
    [_menu removeAllItems];
    [self styleGroup:@"猫咪样式" choices:@[@"经典黑猫",@"奶油橘猫",@"日本短尾三花",@"长毛虎斑"] current:_pet.catStyle action:@selector(catAction:) resource:@"portrait-%ld"];
    [self styleGroup:@"键盘样式" choices:@[@"经典奶油",@"薄荷打字机",@"冰蓝电竞",@"胡桃木"] current:_pet.keyboardStyle action:@selector(keyboardAction:) resource:@"keyboard-%ld"];
    [self styleGroup:@"鼠标样式" choices:@[@"奶油滚轮",@"雾紫鹅卵石",@"冰蓝电竞",@"酒红轨迹球"] current:_pet.mouseStyle action:@selector(mouseAction:) resource:@"mouse-%ld-normal"];
    [self addSizeControl];
    [_menu addItem:NSMenuItem.separatorItem];
    [self entry:@"显示浮动键帽" action:@selector(labelsAction:) menu:_menu].state=_pet.showsLabels?NSControlStateValueOn:NSControlStateValueOff;
    [self entry:@"保持置顶" action:@selector(topAction:) menu:_menu].state=_alwaysOnTop?NSControlStateValueOn:NSControlStateValueOff;
    [self entry:@"鼠标穿透" action:@selector(throughAction:) menu:_menu].state=_through?NSControlStateValueOn:NSControlStateValueOff;
    [_menu addItem:NSMenuItem.separatorItem];
    NSMenuItem *paletteRoot=[self entry:@"热力图配色" action:NULL menu:_menu];
    NSMenu *paletteMenu=[[NSMenu alloc] initWithTitle:@"热力图配色"];paletteRoot.submenu=paletteMenu;
    NSArray *paletteNames=@[@"薄荷珊瑚",@"蓝紫雾",@"冰川青",@"蓝粉莓"];
    [paletteNames enumerateObjectsUsingBlock:^(NSString *name,NSUInteger idx,BOOL *stop){NSMenuItem *choice=[self entry:name action:@selector(heatmapPaletteAction:) menu:paletteMenu];choice.tag=(NSInteger)idx;choice.image=KCHeatmapPaletteSwatch((NSInteger)idx);choice.state=self->_heatmapPalette==(NSInteger)idx?NSControlStateValueOn:NSControlStateValueOff;}];
    [self entry:_heatmapPanel.isVisible?@"关闭输入热力图":@"查看今日输入热力图" action:@selector(toggleHeatmap:) menu:_menu];
    [self entry:@"和 GPT 聊聊" action:@selector(openChat:) menu:_menu];
    [self entry:@"打开每日统计文件夹" action:@selector(statsFolderAction:) menu:_menu];
    if(!_permission)[self entry:@"开启键盘联动…" action:@selector(permissionAction:) menu:_menu];
    else if(!_tap&&_window.visible)[self entry:@"重新连接键盘…" action:@selector(permissionAction:) menu:_menu];
    [_menu addItem:NSMenuItem.separatorItem];
    [self entry:@"回到屏幕右下角" action:@selector(cornerAction:) menu:_menu];
    [self entry:_window.visible?@"暂时隐藏":@"显示小猫" action:@selector(toggleVisible:) menu:_menu];
    [self entry:@"退出键盘小黑猫" action:@selector(quit:) menu:_menu];
}
- (void)menuNeedsUpdate:(NSMenu *)menu { if(menu==_menu && !_menuOpen)[self rebuildMenu]; }
- (void)menuWillOpen:(NSMenu *)menu {
    _menuOpen=YES;
    _resizeAnchor=NSMakePoint(NSMaxX(_window.frame),NSMinY(_window.frame));
}
- (void)menuDidClose:(NSMenu *)menu { _menuOpen=NO; }
- (void)catAction:(NSMenuItem *)item { _pet.catStyle=item.tag;[NSUserDefaults.standardUserDefaults setInteger:item.tag forKey:@"cat"];_pet.needsDisplay=YES; }
- (void)keyboardAction:(NSMenuItem *)item { _pet.keyboardStyle=item.tag;[NSUserDefaults.standardUserDefaults setInteger:item.tag forKey:@"keyboard"];_pet.needsDisplay=YES; }
- (void)mouseAction:(NSMenuItem *)item { _pet.mouseStyle=item.tag;[NSUserDefaults.standardUserDefaults setInteger:item.tag forKey:@"mouse"];_pet.needsDisplay=YES; }
- (void)addSizeControl {
    NSMenuItem *item=[self entry:@"小猫大小" action:NULL menu:_menu];
    NSView *row=[[NSView alloc] initWithFrame:NSMakeRect(0,0,254,56)];
    NSTextField *caption=[NSTextField labelWithString:item.title];
    caption.font=[NSFont menuFontOfSize:0];
    caption.frame=NSMakeRect(16,30,120,20);
    [row addSubview:caption];
    _sizeValue=[NSTextField labelWithString:@""];
    _sizeValue.font=[NSFont monospacedDigitSystemFontOfSize:NSFont.smallSystemFontSize weight:NSFontWeightRegular];
    _sizeValue.textColor=NSColor.secondaryLabelColor;
    _sizeValue.alignment=NSTextAlignmentRight;
    _sizeValue.frame=NSMakeRect(171,30,65,19);
    [row addSubview:_sizeValue];
    _sizeSlider=[NSSlider sliderWithValue:_scale*100 minValue:1 maxValue:200 target:self action:@selector(sizeAction:)];
    _sizeSlider.frame=NSMakeRect(14,5,226,23);
    _sizeSlider.continuous=YES;
    _sizeSlider.accessibilityLabel=item.title;
    [row addSubview:_sizeSlider];
    item.view=row;
    [self updateSizeIndicator];
}
- (void)updateSizeIndicator {
    NSInteger tenths=lround(_scale*1000);
    _sizeValue.stringValue=tenths%10
        ? [NSString stringWithFormat:@"%.1f%%",tenths/10.]
        : [NSString stringWithFormat:@"%ld%%",(long)tenths/10];
    _sizeSlider.accessibilityValueDescription=_sizeValue.stringValue;
}
- (void)sizeAction:(NSSlider *)sender {
    double next=ScaleRatio(@(sender.doubleValue/100.));
    if (next==_scale) return;
    _scale=next;
    _statsButton.frame=NSMakeRect(8*_scale,213*_scale,78*_scale,25*_scale);
    _chatButton.frame=NSMakeRect(8*_scale,180*_scale,78*_scale,25*_scale);
    [self updateSizeIndicator];
    NSRect old=_window.frame;
    NSPoint anchor=_menuOpen?_resizeAnchor:NSMakePoint(NSMaxX(old),NSMinY(old));
    NSSize size=PetSize(_scale);
    [_window setFrame:NSMakeRect(anchor.x-size.width,anchor.y,size.width,size.height) display:YES];
    if(![self windowOnScreen]){
        [self dockToCorner];
        _resizeAnchor=NSMakePoint(NSMaxX(_window.frame),NSMinY(_window.frame));
    }
    [NSUserDefaults.standardUserDefaults setDouble:_scale forKey:@"size"];[self saveOrigin];
}
- (void)labelsAction:(id)sender { _pet.showsLabels=!_pet.showsLabels;[NSUserDefaults.standardUserDefaults setBool:_pet.showsLabels forKey:@"labels"]; }
- (void)topAction:(id)sender { _alwaysOnTop=!_alwaysOnTop;_window.level=_alwaysOnTop?NSFloatingWindowLevel:NSNormalWindowLevel;
    [NSUserDefaults.standardUserDefaults setBool:_alwaysOnTop forKey:@"alwaysOnTop"]; }
- (void)throughAction:(id)sender { _through=!_through;_window.ignoresMouseEvents=_through;[NSUserDefaults.standardUserDefaults setBool:_through forKey:@"mouseThrough"]; }
- (void)openChat:(id)sender {
    if(_chatWindow&&_chatWindow.visible){[_chatWindow makeKeyAndOrderFront:nil];[NSApp activateIgnoringOtherApps:YES];return;}
    _chatHistory=[NSMutableArray array];
    _chatWindow=[[NSWindow alloc] initWithContentRect:NSMakeRect(0,0,430,590) styleMask:NSWindowStyleMaskTitled|NSWindowStyleMaskClosable|NSWindowStyleMaskMiniaturizable|NSWindowStyleMaskResizable backing:NSBackingStoreBuffered defer:NO];
    _chatWindow.title=@"键盘小黑猫 · GPT 聊天";_chatWindow.minSize=NSMakeSize(390,480);_chatWindow.level=NSFloatingWindowLevel;_chatWindow.releasedWhenClosed=NO;
    NSView *root=[[NSView alloc] initWithFrame:NSMakeRect(0,0,430,590)];root.autoresizingMask=NSViewWidthSizable|NSViewHeightSizable;
    NSTextField *heading=[NSTextField labelWithString:@"和小黑猫聊聊"];heading.font=[NSFont systemFontOfSize:19 weight:NSFontWeightSemibold];heading.frame=NSMakeRect(20,545,250,26);[root addSubview:heading];
    _chatModelLabel=[NSTextField labelWithString:[NSString stringWithFormat:@"OpenAI API · %@",_chatModel]];_chatModelLabel.font=[NSFont systemFontOfSize:11];_chatModelLabel.textColor=NSColor.secondaryLabelColor;_chatModelLabel.frame=NSMakeRect(21,525,250,18);[root addSubview:_chatModelLabel];
    NSButton *settings=[NSButton buttonWithTitle:@"API 设置" target:self action:@selector(chatSettings:)];settings.frame=NSMakeRect(330,539,80,30);settings.bezelStyle=NSBezelStyleRounded;settings.autoresizingMask=NSViewMinXMargin;[root addSubview:settings];
    NSScrollView *scroller=[[NSScrollView alloc] initWithFrame:NSMakeRect(20,112,390,400)];scroller.hasVerticalScroller=YES;scroller.borderType=NSBezelBorder;scroller.autoresizingMask=NSViewWidthSizable|NSViewHeightSizable;
    _chatTranscript=[[NSTextView alloc] initWithFrame:NSMakeRect(0,0,390,400)];_chatTranscript.autoresizingMask=NSViewWidthSizable;_chatTranscript.editable=NO;_chatTranscript.selectable=YES;_chatTranscript.font=[NSFont systemFontOfSize:13];_chatTranscript.textContainerInset=NSMakeSize(10,10);_chatTranscript.string=@"小黑猫：你好，我是小黑猫。你可以在这里问我问题。输入内容会发送给 OpenAI API；本机的键盘统计不会自动共享。\n\n";scroller.documentView=_chatTranscript;[root addSubview:scroller];
    _chatInput=[[NSTextField alloc] initWithFrame:NSMakeRect(20,52,300,42)];_chatInput.placeholderString=@"输入消息，按回车发送";_chatInput.target=self;_chatInput.action=@selector(sendChat:);_chatInput.autoresizingMask=NSViewWidthSizable;[root addSubview:_chatInput];
    _chatSendButton=[NSButton buttonWithTitle:@"发送" target:self action:@selector(sendChat:)];_chatSendButton.frame=NSMakeRect(330,52,80,42);_chatSendButton.bezelStyle=NSBezelStyleRounded;_chatSendButton.autoresizingMask=NSViewMinXMargin;[root addSubview:_chatSendButton];
    _chatStatus=[NSTextField labelWithString:@"对话仅在当前窗口保留。只有聊天文字会发送给 API。"];_chatStatus.font=[NSFont systemFontOfSize:10];_chatStatus.textColor=NSColor.secondaryLabelColor;_chatStatus.frame=NSMakeRect(21,22,380,18);_chatStatus.autoresizingMask=NSViewWidthSizable;[root addSubview:_chatStatus];
    _chatWindow.contentView=root;[_chatWindow center];[_chatWindow makeKeyAndOrderFront:nil];[NSApp activateIgnoringOtherApps:YES];[_chatWindow makeFirstResponder:_chatInput];
}
- (BOOL)chatSettings:(id)sender {
    NSAlert *alert=[NSAlert new];alert.messageText=@"连接 OpenAI API";alert.informativeText=@"聊天内容会发送给 OpenAI API。键盘统计和热力图不会自动发送。API 用量由你的 OpenAI API 账户管理。";
    [alert addButtonWithTitle:@"保存"];[alert addButtonWithTitle:@"取消"];[alert addButtonWithTitle:@"删除本机密钥"];
    NSView *form=[[NSView alloc] initWithFrame:NSMakeRect(0,0,360,104)];
    NSTextField *modelTitle=[NSTextField labelWithString:@"模型"];modelTitle.frame=NSMakeRect(0,80,360,18);[form addSubview:modelTitle];
    NSTextField *model=[[NSTextField alloc] initWithFrame:NSMakeRect(0,55,360,24)];model.stringValue=_chatModel?:@"gpt-6.2-astra";[form addSubview:model];
    NSTextField *keyTitle=[NSTextField labelWithString:@"API Key（留空保留当前密钥）"];keyTitle.frame=NSMakeRect(0,30,360,18);[form addSubview:keyTitle];
    NSSecureTextField *key=[[NSSecureTextField alloc] initWithFrame:NSMakeRect(0,5,360,24)];[form addSubview:key];
    alert.accessoryView=form;NSModalResponse result=[alert runModal];
    if(result==NSAlertThirdButtonReturn){[KCChatAPI deleteAPIKey];_chatStatus.stringValue=getenv("OPENAI_API_KEY")?@"本机密钥已删除，环境变量仍有效。":@"本机密钥已删除。";return NO;}
    if(result!=NSAlertFirstButtonReturn)return NO;
    if(key.stringValue.length){NSError *error=nil;if(![KCChatAPI saveAPIKey:key.stringValue error:&error]){NSAlert *failure=[NSAlert new];failure.messageText=@"无法保存 API Key";failure.informativeText=error.localizedDescription;[failure runModal];return NO;}}
    _chatModel=model.stringValue.length?model.stringValue:@"gpt-6.2-astra";[NSUserDefaults.standardUserDefaults setObject:_chatModel forKey:@"chatModel"];
    _chatModelLabel.stringValue=[NSString stringWithFormat:@"OpenAI API · %@",_chatModel];
    _chatStatus.stringValue=[KCChatAPI hasAPIKey]?@"设置已保存。":"模型已保存；请配置 API Key 才能聊天。";return YES;
}
- (void)sendChat:(id)sender {
    NSString *text=[_chatInput.stringValue stringByTrimmingCharactersInSet:NSCharacterSet.whitespaceAndNewlineCharacterSet];if(!text.length||!_chatSendButton.enabled)return;
    if(![KCChatAPI hasAPIKey]){[self chatSettings:nil];if(![KCChatAPI hasAPIKey]){_chatStatus.stringValue=@"请先在 API 设置中配置 OpenAI API Key。";return;}}
    _chatInput.stringValue=@"";[_chatHistory addObject:@{@"role":@"user",@"content":text}];
    _chatTranscript.string=[_chatTranscript.string stringByAppendingFormat:@"你：%@\n\n小黑猫：正在思考…\n\n",text];
    _chatPendingRange=NSMakeRange(_chatTranscript.string.length-[@"小黑猫：正在思考…" length]-2,[@"小黑猫：正在思考…" length]);
    [_chatTranscript scrollRangeToVisible:NSMakeRange(_chatTranscript.string.length,0)];_chatSendButton.enabled=NO;_chatStatus.stringValue=@"小黑猫正在思考…";
    NSUInteger start=_chatHistory.count>20?_chatHistory.count-20:0;NSArray *recent=[_chatHistory subarrayWithRange:NSMakeRange(start,_chatHistory.count-start)];
    NSTextView *targetTranscript=_chatTranscript;NSButton *targetSend=_chatSendButton;NSTextField *targetStatus=_chatStatus;NSMutableArray *targetHistory=_chatHistory;NSRange pendingRange=_chatPendingRange;
    [KCChatAPI sendHistory:recent model:_chatModel completion:^(NSString *answer,NSError *error){dispatch_async(dispatch_get_main_queue(),^{
        NSString *response=error?[NSString stringWithFormat:@"小黑猫：请求失败：%@",error.localizedDescription]:[NSString stringWithFormat:@"小黑猫：%@",answer];
        if(NSMaxRange(pendingRange)<=targetTranscript.string.length)[targetTranscript replaceCharactersInRange:pendingRange withString:response];
        if(!error)[targetHistory addObject:@{@"role":@"assistant",@"content":answer}];
        targetTranscript.string=[targetTranscript.string stringByAppendingString:@"\n\n"];[targetTranscript scrollRangeToVisible:NSMakeRange(targetTranscript.string.length,0)];
        targetSend.enabled=YES;targetStatus.stringValue=error?@"检查网络、API Key、模型名称和 API 账户状态后重试。":@"已连接 OpenAI API。";
    });}];
}
- (void)showPet {
    if(![self windowOnScreen])[self dockToCorner];[_window orderFrontRegardless];[self refreshTap];
}
- (void)cornerAction:(id)sender { [self dockToCorner];[self saveOrigin];[self showPet]; }
- (void)toggleVisible:(id)sender {
    if(_window.visible){[_window orderOut:nil];[_pet clearInput];[self disconnectTap];}else [self showPet];
}
- (BOOL)applicationShouldHandleReopen:(NSApplication *)app hasVisibleWindows:(BOOL)flag { [self showPet];return NO; }
- (void)quit:(id)sender { [NSApp terminate:nil]; }
- (void)heatmapPaletteAction:(NSMenuItem *)item {
    _heatmapPalette=item.tag;[NSUserDefaults.standardUserDefaults setInteger:_heatmapPalette forKey:@"heatmapPalette"];
    if(_heatmapPanel){((KCHeatmapView *)_heatmapPanel.contentView).palette=_heatmapPalette;_heatmapPanel.contentView.needsDisplay=YES;}
}
- (void)toggleHeatmap:(id)sender {
    if(_heatmapPanel.isVisible){[_heatmapPanel orderOut:nil];return;}
    KCRollover();KCSaveStats();NSRect visible=(_window.screen?:NSScreen.mainScreen).visibleFrame;
    NSRect frame=NSMakeRect(NSMinX(visible)+MAX(0,(NSWidth(visible)-980)/2),NSMinY(visible)+MAX(0,(NSHeight(visible)-490)/2),980,490);
    _heatmapPanel=[[KCHeatmapPanel alloc] initWithContentRect:frame styleMask:NSWindowStyleMaskBorderless|NSWindowStyleMaskNonactivatingPanel backing:NSBackingStoreBuffered defer:NO];
    _heatmapPanel.opaque=NO;_heatmapPanel.backgroundColor=NSColor.clearColor;_heatmapPanel.hasShadow=NO;_heatmapPanel.level=NSFloatingWindowLevel;
    _heatmapPanel.collectionBehavior=NSWindowCollectionBehaviorCanJoinAllSpaces|NSWindowCollectionBehaviorFullScreenAuxiliary|NSWindowCollectionBehaviorIgnoresCycle;
    KCHeatmapView *view=[[KCHeatmapView alloc] initWithFrame:NSMakeRect(0,0,980,490) counts:KCKeyCounts keyTotal:KCTotalKeys mouseClicks:KCMouseClicks palette:_heatmapPalette];
    NSButton *close=[NSButton buttonWithTitle:@"×" target:self action:@selector(closeHeatmap:)];close.frame=NSMakeRect(928,12,34,30);close.bordered=NO;close.wantsLayer=YES;close.layer.cornerRadius=8;close.layer.backgroundColor=[NSColor colorWithWhite:.08 alpha:.48].CGColor;
    close.attributedTitle=[[NSAttributedString alloc] initWithString:@"×" attributes:@{NSFontAttributeName:[NSFont systemFontOfSize:22 weight:NSFontWeightMedium],NSForegroundColorAttributeName:NSColor.whiteColor}];[view addSubview:close];
    _heatmapPanel.contentView=view;[_heatmapPanel orderFrontRegardless];
}
- (void)closeHeatmap:(id)sender { [_heatmapPanel orderOut:nil]; }
- (void)statsFolderAction:(id)sender { KCSaveStats();[[NSFileManager defaultManager] createDirectoryAtPath:KCStatsDirectory withIntermediateDirectories:YES attributes:nil error:nil];[[NSWorkspace sharedWorkspace] openFile:KCStatsDirectory]; }
- (void)applicationWillTerminate:(NSNotification *)n { KCSaveStats();[_timer invalidate];[self saveOrigin];[self disconnectTap];[_heatmapPanel orderOut:nil]; }
@end

int main(int argc,const char *argv[]) {
    @autoreleasepool {
        NSApplication *app=NSApplication.sharedApplication;[app setActivationPolicy:NSApplicationActivationPolicyAccessory];
        __attribute__((objc_precise_lifetime)) KCController *controller=[KCController new];
        app.delegate=controller;[app run];
    }
    return 0;
}
