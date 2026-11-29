#import "ChatAPI.h"
#import <Security/Security.h>
#include <stdlib.h>

static NSString * const KCKeychainService=@"com.keycat.desktop.openai";
static NSString * const KCKeychainAccount=@"api-key";

@implementation KCChatAPI
+ (NSString *)apiKey {
    const char *environment=getenv("OPENAI_API_KEY");if(environment&&environment[0])return [NSString stringWithUTF8String:environment];
    NSDictionary *query=@{(__bridge id)kSecClass:(__bridge id)kSecClassGenericPassword,
                          (__bridge id)kSecAttrService:KCKeychainService,(__bridge id)kSecAttrAccount:KCKeychainAccount,
                          (__bridge id)kSecReturnData:@YES,(__bridge id)kSecMatchLimit:(__bridge id)kSecMatchLimitOne};
    CFTypeRef result=NULL;OSStatus status=SecItemCopyMatching((__bridge CFDictionaryRef)query,&result);
    if(status!=errSecSuccess||!result)return nil;NSData *data=CFBridgingRelease(result);return [[NSString alloc] initWithData:data encoding:NSUTF8StringEncoding];
}
+ (BOOL)hasAPIKey { return self.apiKey.length>0; }
+ (BOOL)saveAPIKey:(NSString *)key error:(NSError **)error {
    NSData *data=[key dataUsingEncoding:NSUTF8StringEncoding];NSDictionary *query=@{(__bridge id)kSecClass:(__bridge id)kSecClassGenericPassword,
        (__bridge id)kSecAttrService:KCKeychainService,(__bridge id)kSecAttrAccount:KCKeychainAccount};
    NSDictionary *update=@{(__bridge id)kSecValueData:data};OSStatus status=SecItemUpdate((__bridge CFDictionaryRef)query,(__bridge CFDictionaryRef)update);
    if(status==errSecItemNotFound){NSMutableDictionary *item=[query mutableCopy];item[(__bridge id)kSecValueData]=data;item[(__bridge id)kSecAttrAccessible]=(__bridge id)kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly;status=SecItemAdd((__bridge CFDictionaryRef)item,NULL);}
    if(status==errSecSuccess)return YES;
    if(error)*error=[NSError errorWithDomain:NSOSStatusErrorDomain code:status userInfo:@{NSLocalizedDescriptionKey:[NSString stringWithFormat:@"Keychain 错误 (%d)",(int)status]}];return NO;
}
+ (void)deleteAPIKey {
    NSDictionary *query=@{(__bridge id)kSecClass:(__bridge id)kSecClassGenericPassword,(__bridge id)kSecAttrService:KCKeychainService,(__bridge id)kSecAttrAccount:KCKeychainAccount};
    SecItemDelete((__bridge CFDictionaryRef)query);
}
+ (void)sendHistory:(NSArray<NSDictionary<NSString *,NSString *> *> *)history model:(NSString *)model completion:(void (^)(NSString *,NSError *))completion {
    NSString *key=self.apiKey;if(!key.length){completion(nil,[NSError errorWithDomain:@"KeycatChat" code:401 userInfo:@{NSLocalizedDescriptionKey:@"请先配置 OpenAI API Key。"}]);return;}
    NSDictionary *body=@{ @"model":model.length?model:@"gpt-6.2-astra",
        @"instructions":@"你是键盘小黑猫桌面伙伴，友好、自然地用中文回答。除非用户在本次对话中主动提供，不要声称你能读取用户的键盘内容、鼠标轨迹或本机文件。",
        @"input":history };
    NSError *jsonError=nil;NSData *data=[NSJSONSerialization dataWithJSONObject:body options:0 error:&jsonError];if(!data){completion(nil,jsonError);return;}
    NSMutableURLRequest *request=[NSMutableURLRequest requestWithURL:[NSURL URLWithString:@"https://api.openai.com/v1/responses"]];
    request.HTTPMethod=@"POST";request.timeoutInterval=90;[request setValue:[NSString stringWithFormat:@"Bearer %@",key] forHTTPHeaderField:@"Authorization"];
    [request setValue:@"application/json" forHTTPHeaderField:@"Content-Type"];request.HTTPBody=data;
    [[[NSURLSession sharedSession] dataTaskWithRequest:request completionHandler:^(NSData *responseData,NSURLResponse *response,NSError *networkError){
        if(networkError){completion(nil,networkError);return;}
        NSDictionary *root=responseData?[NSJSONSerialization JSONObjectWithData:responseData options:NSJSONReadingMutableContainers error:nil]:nil;
        NSInteger status=[(NSHTTPURLResponse *)response statusCode];
        if(status<200||status>=300){NSString *message=root[@"error"][@"message"]?:[NSString stringWithFormat:@"HTTP %ld",(long)status];completion(nil,[NSError errorWithDomain:@"KeycatChat" code:status userInfo:@{NSLocalizedDescriptionKey:message}]);return;}
        NSMutableString *answer=[NSMutableString string];
        for(NSDictionary *item in root[@"output"]){for(NSDictionary *part in item[@"content"]){if([part[@"text"] isKindOfClass:NSString.class])[answer appendString:part[@"text"]];}}
        if(!answer.length){completion(nil,[NSError errorWithDomain:@"KeycatChat" code:500 userInfo:@{NSLocalizedDescriptionKey:@"模型没有返回文本内容。"}]);return;}
        completion(answer,nil);
    }] resume];
}
@end
