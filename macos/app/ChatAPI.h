#import <Foundation/Foundation.h>

@interface KCChatAPI : NSObject
+ (NSString *)apiKey;
+ (BOOL)hasAPIKey;
+ (BOOL)saveAPIKey:(NSString *)key error:(NSError **)error;
+ (void)deleteAPIKey;
+ (void)sendHistory:(NSArray<NSDictionary<NSString *,NSString *> *> *)history
              model:(NSString *)model
         completion:(void (^)(NSString *answer, NSError *error))completion;
@end
