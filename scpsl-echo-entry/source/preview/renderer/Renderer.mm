// A frame-accurate preview of the game's local-space toy assembly. Each vertex
// carries a rigid-group index. No simulated camera or extra art layers.
#import <Foundation/Foundation.h>
#import <Metal/Metal.h>
#include <simd/simd.h>
#include <vector>
#include <algorithm>
#include <cmath>
#include <cstdio>
#include <cstdlib>
#include <cstdint>
#include <cstring>

using V = simd_float3;
using Q = simd_float4;
struct Pose { Q p, q; };
struct Vertex { V p, n, rgb; uint32_t group; float polish, glow, pad; };
struct Lamp { Q center, rgb; };
struct Source { V p, rgb; float range, power; uint32_t group; };
using std::min;
using std::max;
struct Params { uint32_t w,h,nLight,frame; float aspect,slope,exposure,ao; };

[[noreturn]] static void fail(const char *msg){
    fprintf(stderr,"Echo render: %s\n",msg); std::exit(2);
}
static V v(NSArray *a){
    if(a.count<3) fail("A position or size needs three components.");
    return V{[a[0] floatValue],[a[1] floatValue],[a[2] floatValue]};
}
static Q q(NSArray *a, NSUInteger i=0){
    if(a.count<i+4) fail("A quaternion needs four components.");
    Q r=Q{[a[i] floatValue],[a[i+1] floatValue],[a[i+2] floatValue],[a[i+3] floatValue]};
    if(!(simd_length_squared(r)>0.0001f)) fail("Invalid quaternion.");
    return simd_normalize(r);
}
static V rot(Q r,V a){ return a+2.f*simd_cross(r.xyz,simd_cross(r.xyz,a)+r.w*a); }
static V rgb(uint32_t n){
    return V{float(n>>16&255),float(n>>8&255),float(n&255)}/255.f;
}
static float sat(float f){return min(1.f,max(0.f,f));}

struct Mesh {
    std::vector<Vertex> vertices;
    std::vector<uint32_t> indices;
    std::vector<Source> lights;
    size_t groups=0;
    Q orient;
    V offset, ink;
    uint32_t group=0;
    float polish=0, glow=0;

    void emit(V p,V n){
        vertices.push_back(Vertex{offset+rot(orient,p),rot(orient,n),ink,group,polish,glow,0});
    }
    template <class F> void grid(int x,int y,F fn){
        auto start=uint32_t(vertices.size());
        for(int j=0;j<=y;++j)for(int i=0;i<=x;++i)fn(i,j);
        for(int j=0;j<y;++j)for(int i=0;i<x;++i){
            uint32_t a=start+j*(x+1)+i,b=a+x+1;
            indices.insert(indices.end(),{a,a+1,b,a+1,b+1,b});
        }
    }
    void box(V half){
        // Normal-continuous fillets inside the original object's bounds.
        const float radius=min(simd_reduce_min(half)*.16f,simd_reduce_max(half)*.024f);
        auto face=[&](int major,int sign){
            int a=(major+1)%3,b=(major+2)%3;
            const float neg[]={-1,-.46f,0,0,.46f,1};
            grid(5,5,[&](int i,int j){
                V n=V{0,0,0},p;
                n[major]=sign;n[a]=neg[i];n[b]=neg[j];n=simd_normalize(n);
                p[major]=sign;p[a]=i<3?-1.f:1.f;p[b]=j<3?-1.f:1.f;
                emit(p*(half-radius)+radius*n,n);
            });
        };
        for(int d=0;d<3;++d){face(d,1);face(d,-1);}
    }
    void ball(V half){
        const int k=32,l=20;
        grid(k,l,[&](int i,int j){
            const float a=2.f*M_PI*i/k,b=M_PI*(float(j)/l-.5f);
            const V p=V{cosf(a)*cosf(b),sinf(b),sinf(a)*cosf(b)};
            emit(p*half,simd_normalize(p/half));
        });
    }
    void tube(V half){
        const int k=48;
        const float radius=.095f*simd_reduce_min(half);
        grid(k,9,[&](int i,int j){
            const float a=2.f*M_PI*i/k;
            const float sign=j<5?-1.f:1.f;
            const int ring=j<5?j:9-j;
            const float b=M_PI*.5f*max(0,ring-1)/3.f;
            V n=V{cosf(a)/half.x,0,sinf(a)/half.z};
            n=simd_normalize(n)*sinf(b)+V{0,sign*cosf(b),0};
            V p=V{cosf(a)*(half.x-radius),sign*(half.y-radius),sinf(a)*(half.z-radius)};
            if(!ring)p.x=p.z=0;
            emit(p+radius*n,n);
        });
    }
    void load(NSArray *all){
        groups=all.count;
        for(NSDictionary *g in all){
            for(NSDictionary *piece in g[@"parts"]){
                offset=v(piece[@"p"]);
                ink=rgb([piece[@"rgb"] unsignedIntValue]);
                NSString *kind=piece[@"shape"];
                if([kind isEqualToString:@"light"]){
                    lights.push_back({offset,ink,[piece[@"range"] floatValue],[piece[@"intensity"] floatValue],group});continue;
                }
                orient=q(piece[@"q"]);
                V half=v(piece[@"s"])*.5f;
                if(simd_reduce_min(half)<1.e-6f)fail("Invalid primitive dimension.");
                const float hi=simd_reduce_max(ink),lo=simd_reduce_min(ink);
                const float thin=sat(1.12f-4.f*simd_reduce_min(half)/simd_reduce_max(half));
                polish=.20f+.24f*thin+.25f*sat((hi-lo)*1.3f);
                glow=sat((hi-.8f)*5.f)*(.11f+.89f*thin)*(.29f+sat((hi-lo)*1.65f));
                if([kind isEqualToString:@"box"])box(half);
                else if([kind isEqualToString:@"ball"])ball(half);
                else if([kind isEqualToString:@"tube"])tube(half);
                else fail("Unknown primitive.");
            }
            ++group;
        }
        if(vertices.empty()) fail("Empty scene.");
    }
};
static const char *source=
#include "Shader.metal.inc"
;
static int number(const char *s){
    char *end=nullptr;long n=strtol(s,&end,10);
    if(!end||*end||n<0||n>1000000)fail("Invalid integer argument.");
    return (int)n;
}

int main(int argc, char **argv){ @autoreleasepool{
    if(argc!=6)fail("usage: render scene.json width height start_frame count > frames.rgba");
    int w=number(argv[2]), h=number(argv[3]), first=number(argv[4]), count=number(argv[5]);
    if(w<32||h<32||w>8192||h>8192)fail("Invalid image dimensions.");
    NSError *err=nil;
    NSData *data=[NSData dataWithContentsOfFile:[NSString stringWithUTF8String:argv[1]]];
    if(!data)fail("Missing scene.");
    NSDictionary *scene=[NSJSONSerialization JSONObjectWithData:data options:0 error:&err];
    if(!scene)fail(err.localizedDescription.UTF8String);
    NSArray *frames=scene[@"frames"];
    if(first+count>(int)frames.count)fail("Requested frames exceed scene length.");
    Mesh mesh;mesh.load(scene[@"groups"]);
    id<MTLDevice> device=MTLCreateSystemDefaultDevice();
    if(!device)fail("No Metal GPU.");
    auto library=[device newLibraryWithSource:[NSString stringWithUTF8String:source] options:nil error:&err];
    if(!library)fail(err.localizedDescription.UTF8String);
    auto pd=[MTLRenderPipelineDescriptor new];
    pd.vertexFunction=[library newFunctionWithName:@"vertexStage"];
    pd.fragmentFunction=[library newFunctionWithName:@"fragmentStage"];
    pd.colorAttachments[0].pixelFormat=MTLPixelFormatRGBA16Float;
    pd.colorAttachments[1].pixelFormat=MTLPixelFormatRGBA16Float;
    pd.depthAttachmentPixelFormat=MTLPixelFormatDepth32Float;
    auto surface=[device newRenderPipelineStateWithDescriptor:pd error:&err];
    if(!surface)fail(err.localizedDescription.UTF8String);
    auto shadowPD=[MTLRenderPipelineDescriptor new];
    shadowPD.vertexFunction=[library newFunctionWithName:@"shadowStage"];
    shadowPD.depthAttachmentPixelFormat=MTLPixelFormatDepth32Float;
    auto shadowPass=[device newRenderPipelineStateWithDescriptor:shadowPD error:&err];
    if(!shadowPass)fail(err.localizedDescription.UTF8String);
    id<MTLTexture> maps[2];
    for(int a=0;a<2;a++){
        auto desc=[MTLTextureDescriptor texture2DDescriptorWithPixelFormat:MTLPixelFormatDepth32Float width:2048 height:2048 mipmapped:NO];
        desc.storageMode=MTLStorageModePrivate;
        desc.usage=MTLTextureUsageRenderTarget|MTLTextureUsageShaderRead;
        maps[a]=[device newTextureWithDescriptor:desc];
    }
    auto compute=[&](NSString *name){
        NSError *e=nil;
        auto ps=[device newComputePipelineStateWithFunction:[library newFunctionWithName:name] error:&e];
        if(!ps)fail(e.localizedDescription.UTF8String);return ps;
    };
    auto shade=compute(@"occlude"),post=compute(@"resolve");
    auto ds=[MTLDepthStencilDescriptor new];
    ds.depthCompareFunction=MTLCompareFunctionLess;ds.depthWriteEnabled=YES;
    auto depthTest=[device newDepthStencilStateWithDescriptor:ds];
    auto queue=[device newCommandQueue];
    const int sample=getenv("ECHO_SS")?max(1,min(2,atoi(getenv("ECHO_SS")))):2;
    const int rw=w*sample,rh=h*sample;
    auto texture=[&](MTLPixelFormat format,MTLTextureUsage usage,bool mip=false){
        auto desc=[MTLTextureDescriptor texture2DDescriptorWithPixelFormat:format width:rw height:rh mipmapped:mip];
        desc.usage=usage;desc.storageMode=MTLStorageModePrivate;
        return [device newTextureWithDescriptor:desc];
    };
    auto g0=texture(MTLPixelFormatRGBA16Float,MTLTextureUsageRenderTarget|MTLTextureUsageShaderRead);
    auto g1=texture(MTLPixelFormatRGBA16Float,MTLTextureUsageRenderTarget|MTLTextureUsageShaderRead);
    auto z=texture(MTLPixelFormatDepth32Float,MTLTextureUsageRenderTarget);
    auto hdr=texture(MTLPixelFormatRGBA16Float,MTLTextureUsageShaderRead|MTLTextureUsageShaderWrite,true);
    if(!g0||!g1||!z||!hdr)fail("Failed to allocate preview targets.");
    auto vb=[device newBufferWithBytes:mesh.vertices.data() length:mesh.vertices.size()*sizeof(Vertex) options:MTLResourceStorageModeShared];
    auto ib=[device newBufferWithBytes:mesh.indices.data() length:mesh.indices.size()*4 options:MTLResourceStorageModeShared];
    id<MTLBuffer> results[3], poses[3], sources[3];
    id<MTLCommandBuffer> pending[3]={nil,nil,nil};
    for(int k=0;k<3;++k){
        results[k]=[device newBufferWithLength:4*w*h options:MTLResourceStorageModeShared];
        poses[k]=[device newBufferWithLength:mesh.groups*sizeof(Pose) options:MTLResourceStorageModeShared];
        sources[k]=[device newBufferWithLength:max<size_t>(1,mesh.lights.size())*sizeof(Lamp) options:MTLResourceStorageModeShared];
    }
    double tick=CFAbsoluteTimeGetCurrent();
    fprintf(stderr,"%lu groups, %lu lights, %zu triangles, %dx%d at %dx\n",mesh.groups,mesh.lights.size(),mesh.indices.size()/3,w,h,sample);
    for(int k=0;k<count+3;k++) @autoreleasepool{
        const int b=k%3;
        if(pending[b]){
            [pending[b] waitUntilCompleted];
            if(pending[b].error)fail(pending[b].error.localizedDescription.UTF8String);
            if(fwrite(results[b].contents,4,w*h,stdout)!=size_t(w*h))fail("RGBA destination unavailable.");
        }
        if(k>=count)continue;
        NSArray *frame=frames[first+k];
        if(frame.count!=mesh.groups)fail("Frame pose count does not match group count.");
        Pose *objects=(Pose *)poses[b].contents;
        for(NSUInteger n=0;n<frame.count;++n){
            id el=frame[n];
            if(el==[NSNull null])objects[n]={{0,0,0,0},{0,0,0,1}};
            else{V p=v(el);objects[n]={{p.x,p.y,p.z,1},q(el,3)};}
        }
        Lamp *ls=(Lamp*)sources[b].contents;
        uint32_t nlights=0;
        for(const Source &s:mesh.lights)if(objects[s.group].p.w>0 && s.range>0 && s.power>0){
            Pose obj=objects[s.group];
            V p=rot(obj.q,s.p)+obj.p.xyz;
            ls[nlights++]={{p.x,p.y,p.z,s.range},{s.rgb.x,s.rgb.y,s.rgb.z,s.power}};
        }
        Params params={uint32_t(w),uint32_t(h),nlights,uint32_t(first+k),float(w)/h,tanf(32.f*M_PI/180.f),1.f,1.f};
        if(getenv("ECHO_EXPOSURE"))params.exposure=atof(getenv("ECHO_EXPOSURE"));
        if(getenv("ECHO_AO"))params.ao=atof(getenv("ECHO_AO"));
        auto cb=[queue commandBuffer];
        for(int i=0;i<2;++i){
            auto shadow=[MTLRenderPassDescriptor renderPassDescriptor];
            shadow.depthAttachment.texture=maps[i];
            shadow.depthAttachment.loadAction=MTLLoadActionClear;
            shadow.depthAttachment.storeAction=MTLStoreActionStore;
            shadow.depthAttachment.clearDepth=1;
            auto pass=[cb renderCommandEncoderWithDescriptor:shadow];
            [pass setRenderPipelineState:shadowPass];[pass setDepthStencilState:depthTest];
            [pass setVertexBuffer:vb offset:0 atIndex:0];[pass setVertexBuffer:poses[b] offset:0 atIndex:1];
            [pass setVertexBytes:&i length:4 atIndex:2];
            [pass setDepthBias:1.4f slopeScale:1.75f clamp:.001f];
            [pass drawIndexedPrimitives:MTLPrimitiveTypeTriangle indexCount:mesh.indices.size() indexType:MTLIndexTypeUInt32 indexBuffer:ib indexBufferOffset:0];
            [pass endEncoding];
        }
        auto pass=[MTLRenderPassDescriptor renderPassDescriptor];
        for(int i=0;i<2;i++){
            auto col=pass.colorAttachments[i];col.texture=i?g1:g0;
            col.loadAction=MTLLoadActionClear;col.storeAction=MTLStoreActionStore;
            col.clearColor=MTLClearColorMake(0,0,0,0);
        }
        pass.depthAttachment.texture=z;
        pass.depthAttachment.loadAction=MTLLoadActionClear;
        pass.depthAttachment.storeAction=MTLStoreActionDontCare;
        pass.depthAttachment.clearDepth=1;
        auto enc=[cb renderCommandEncoderWithDescriptor:pass];
        [enc setRenderPipelineState:surface];
        [enc setDepthStencilState:depthTest];
        [enc setVertexBuffer:vb offset:0 atIndex:0];
        [enc setVertexBuffer:poses[b] offset:0 atIndex:1];
        [enc setVertexBytes:&params length:sizeof(params) atIndex:2];
        [enc setFragmentBuffer:sources[b] offset:0 atIndex:0];
        [enc setFragmentBytes:&params length:sizeof(params) atIndex:1];
        [enc setFragmentTexture:maps[0] atIndex:0];[enc setFragmentTexture:maps[1] atIndex:1];
        [enc drawIndexedPrimitives:MTLPrimitiveTypeTriangle indexCount:mesh.indices.size() indexType:MTLIndexTypeUInt32 indexBuffer:ib indexBufferOffset:0];
        [enc endEncoding];
        auto dispatch=[&](id<MTLComputePipelineState> pipeline,bool finish){
            auto run=[cb computeCommandEncoder];
            [run setComputePipelineState:pipeline];
            [run setBytes:&params length:sizeof(params) atIndex:0];
            [run setTexture:hdr atIndex:0];
            if(finish)[run setBuffer:results[b] offset:0 atIndex:1];
            else{[run setTexture:g0 atIndex:1];[run setTexture:g1 atIndex:2];}
            [run dispatchThreads:MTLSizeMake(finish?w:rw,finish?h:rh,1) threadsPerThreadgroup:MTLSizeMake(16,8,1)];
            [run endEncoding];
        };
        dispatch(shade,false);
        auto mip=[cb blitCommandEncoder];[mip generateMipmapsForTexture:hdr];[mip endEncoding];
        dispatch(post,true);
        [cb commit];pending[b]=cb;
        if(k && k%120==0)fprintf(stderr,"  %d/%d (%.1f fps)\n",k,count,k/(CFAbsoluteTimeGetCurrent()-tick));
    }
    fprintf(stderr,"Rendered %d frames in %.2fs.\n",count,CFAbsoluteTimeGetCurrent()-tick);
    return 0;
}}
